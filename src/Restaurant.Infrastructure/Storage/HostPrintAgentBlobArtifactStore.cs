using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Microsoft.Extensions.Options;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Options;

namespace Restaurant.Infrastructure.Storage;

public sealed class HostPrintAgentBlobArtifactStore : IHostPrintAgentArtifactStore
{
    public const string TemplateSetupBlob = "host-print/templates/HostPrintSetup.exe";
    public const string TemplatePayloadPrefix = "host-print/templates/payload/";
    public const string InstallPrefix = "host-print/installs/";

    private static readonly HashSet<string> SkipPayloadNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".gitkeep",
        "config.production.json",
        "config.development.json",
        "config.development.local.json",
        "config.production.local.json",
    };

    private readonly AzureBlobGeneratedFileStorageOptions _blob;
    private readonly object _gate = new();
    private BlobContainerClient? _container;
    private byte[]? _cachedSetup;
    private IReadOnlyList<HostPrintAgentPayloadFile>? _cachedPayload;

    public HostPrintAgentBlobArtifactStore(IOptions<GeneratedFileStorageOptions> options)
    {
        _blob = options.Value.AzureBlob;
    }

    public async Task<byte[]?> TryGetTemplateSetupAsync(CancellationToken cancellationToken = default)
    {
        if (_cachedSetup is { Length: > 0 })
            return _cachedSetup;

        var container = TryGetContainer();
        if (container is null)
            return null;

        await container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var client = container.GetBlobClient(TemplateSetupBlob);
        if (!await client.ExistsAsync(cancellationToken))
            return null;

        using var buffer = new MemoryStream();
        await client.DownloadToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        if (bytes.Length == 0)
            return null;

        lock (_gate)
            _cachedSetup = bytes;

        return bytes;
    }

    public async Task<IReadOnlyList<HostPrintAgentPayloadFile>?> TryGetPayloadFilesAsync(
        CancellationToken cancellationToken = default)
    {
        if (_cachedPayload is { Count: > 0 })
            return _cachedPayload;

        var container = TryGetContainer();
        if (container is null)
            return null;

        var files = new List<HostPrintAgentPayloadFile>();
        await foreach (var item in container.GetBlobsAsync(
            prefix: TemplatePayloadPrefix,
            cancellationToken: cancellationToken))
        {
            var name = Path.GetFileName(item.Name.Replace('\\', '/'));
            if (string.IsNullOrWhiteSpace(name) || SkipPayloadNames.Contains(name))
                continue;
            if (name.Contains("development", StringComparison.OrdinalIgnoreCase)
                || name.Contains("HostPrintDev", StringComparison.OrdinalIgnoreCase))
                continue;

            var client = container.GetBlobClient(item.Name);
            using var buffer = new MemoryStream();
            await client.DownloadToAsync(buffer, cancellationToken);
            files.Add(new HostPrintAgentPayloadFile { Name = name, Content = buffer.ToArray() });
        }

        if (files.Count == 0)
            return null;

        lock (_gate)
            _cachedPayload = files;

        return files;
    }

    public async Task<string?> TryUploadInstallFileAsync(
        string token,
        string fileName,
        byte[] content,
        string contentType,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default)
    {
        var container = TryGetContainer();
        if (container is null || string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(fileName))
            return null;

        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName))
            return null;

        await container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blob = container.GetBlobClient($"{InstallPrefix}{token}/{safeName}");
        await using var stream = new MemoryStream(content, writable: false);
        await blob.UploadAsync(
            stream,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders
                {
                    ContentType = contentType,
                    ContentDisposition = $"attachment; filename=\"{safeName}\"",
                },
            },
            cancellationToken);

        return TrySas(blob, DateTimeOffset.UtcNow.Add(lifetime));
    }

    public async Task<int> PublishTemplatesFromDiskAsync(
        string setupPath,
        string payloadDirectory,
        CancellationToken cancellationToken = default)
    {
        var container = TryGetContainer()
            ?? throw new InvalidOperationException("Falta GeneratedFiles:AzureBlob:ConnectionString.");

        await container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var uploaded = 0;
        if (File.Exists(setupPath))
        {
            await UploadFileAsync(
                container.GetBlobClient(TemplateSetupBlob),
                setupPath,
                "application/octet-stream",
                "HostPrintSetup.exe",
                cancellationToken);
            uploaded++;
        }

        if (!Directory.Exists(payloadDirectory))
            return uploaded;

        foreach (var file in Directory.EnumerateFiles(payloadDirectory))
        {
            var name = Path.GetFileName(file);
            if (SkipPayloadNames.Contains(name)
                || name.EndsWith(".local.json", StringComparison.OrdinalIgnoreCase)
                || name.Contains("development", StringComparison.OrdinalIgnoreCase)
                || name.Contains("HostPrintDev", StringComparison.OrdinalIgnoreCase))
                continue;

            var contentType = name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                ? "text/plain"
                : "application/octet-stream";
            await UploadFileAsync(
                container.GetBlobClient(TemplatePayloadPrefix + name),
                file,
                contentType,
                name,
                cancellationToken);
            uploaded++;
        }

        lock (_gate)
        {
            _cachedSetup = null;
            _cachedPayload = null;
        }

        return uploaded;
    }

    private static async Task UploadFileAsync(
        BlobClient blob,
        string path,
        string contentType,
        string downloadName,
        CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        await blob.UploadAsync(
            stream,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders
                {
                    ContentType = contentType,
                    ContentDisposition = $"attachment; filename=\"{downloadName}\"",
                },
            },
            cancellationToken);
    }

    private BlobContainerClient? TryGetContainer()
    {
        if (_container is not null)
            return _container;

        if (string.IsNullOrWhiteSpace(_blob.ConnectionString))
            return null;

        lock (_gate)
        {
            if (_container is not null)
                return _container;

            try
            {
                var service = new BlobServiceClient(_blob.ConnectionString);
                _container = service.GetBlobContainerClient(
                    string.IsNullOrWhiteSpace(_blob.ContainerName) ? "generated-files" : _blob.ContainerName);
                return _container;
            }
            catch
            {
                return null;
            }
        }
    }

    private static string? TrySas(BlobClient blob, DateTimeOffset expires)
    {
        if (!blob.CanGenerateSasUri)
            return null;

        var sas = new BlobSasBuilder
        {
            BlobContainerName = blob.BlobContainerName,
            BlobName = blob.Name,
            Resource = "b",
            StartsOn = DateTimeOffset.UtcNow.AddMinutes(-5),
            ExpiresOn = expires,
        };
        sas.SetPermissions(BlobSasPermissions.Read);
        return blob.GenerateSasUri(sas).ToString();
    }
}
