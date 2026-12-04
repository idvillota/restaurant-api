using System.IO.Compression;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Options;
using Restaurant.Application.Features.KitchenPrinters;

namespace Restaurant.Infrastructure.Services;

public sealed class HostPrintAgentPackageService : IHostPrintAgentPackageService
{
    private static readonly TimeSpan InstallLifetime = TimeSpan.FromHours(2);

    private static readonly HashSet<string> PayloadSkipNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "config.production.json",
        "config.development.json",
        "config.development.local.json",
        "config.production.local.json",
        "HostImprimir.bat",
        "HostImprimirDev.bat",
        "InstalarHostPrint.bat",
        "copy-state.json",
        ".gitkeep",
    };

    private readonly ICurrentTenantContext _tenant;
    private readonly IKitchenPrinterService _kitchenPrinters;
    private readonly IHostPrintInstallTicketStore _tickets;
    private readonly IHostPrintAgentArtifactStore _artifacts;
    private readonly GeneratedFileStorageOptions _generatedFiles;
    private readonly HostPrintAgentOptions _agent;
    private readonly IHostEnvironment _environment;

    public HostPrintAgentPackageService(
        ICurrentTenantContext tenant,
        IKitchenPrinterService kitchenPrinters,
        IHostPrintInstallTicketStore tickets,
        IHostPrintAgentArtifactStore artifacts,
        IOptions<GeneratedFileStorageOptions> generatedFiles,
        IOptions<HostPrintAgentOptions> agent,
        IHostEnvironment environment)
    {
        _tenant = tenant;
        _kitchenPrinters = kitchenPrinters;
        _tickets = tickets;
        _artifacts = artifacts;
        _generatedFiles = generatedFiles.Value;
        _agent = agent.Value;
        _environment = environment;
    }

    public async Task<HostPrintAgentPackage> BuildSetupAsync(
        HostPrintAgentPackageRequest request,
        string apiUrl,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenant.TenantId
            ?? throw new InvalidOperationException("No hay un local seleccionado.");

        var stations = await _kitchenPrinters.ListStationsAsync(cancellationToken);
        var knownCodes = stations
            .Where(s => s.IsActive)
            .Select(s => s.Code.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var printers = HostPrintAgentConfigBuilder.MapPrinters(request.Printers, knownCodes);
        var connectionString = _generatedFiles.AzureBlob.ConnectionString?.Trim() ?? string.Empty;
        var json = HostPrintAgentConfigBuilder.ToJson(new HostPrintAgentConfigSnapshot
        {
            ApiUrl = apiUrl,
            WorkRoot = _agent.WorkRoot,
            ConnectionString = connectionString,
            ContainerName = string.IsNullOrWhiteSpace(_generatedFiles.AzureBlob.ContainerName)
                ? "generated-files"
                : _generatedFiles.AzureBlob.ContainerName,
            TenantId = tenantId,
            Printers = printers,
            SumatraPath = _agent.SumatraPath,
        });

        var template = await ResolveSetupBytesAsync(cancellationToken);
        var payload = await ResolvePayloadAsync(cancellationToken);
        var runtimeZip = ZipPayload(payload);
        var token = HostPrintSetupStamp.NewToken();

        var runtimeUrl = await _artifacts.TryUploadInstallFileAsync(
            token,
            "HostPrint-runtime.zip",
            runtimeZip,
            "application/zip",
            InstallLifetime,
            cancellationToken);

        var stamped = HostPrintSetupStamp.Append(
            template,
            new HostPrintSetupEnvelope
            {
                Token = token,
                ApiUrl = apiUrl,
                InstallDirectory = _agent.InstallDirectory,
                ConfigJson = json,
                RuntimeUrl = runtimeUrl,
            });

        var setupUrl = await _artifacts.TryUploadInstallFileAsync(
            token,
            "HostPrint-Setup.exe",
            stamped,
            "application/octet-stream",
            InstallLifetime,
            cancellationToken);

        _tickets.Issue(token, stamped, InstallLifetime);

        return new HostPrintAgentPackage
        {
            Content = stamped,
            FileName = "HostPrint-Setup.exe",
            Token = token,
            DownloadUrl = setupUrl,
            IncludesRuntime = payload.Count > 0,
            ContentType = "application/octet-stream",
        };
    }

    public HostPrintAgentPackage BuildRuntime(string token)
    {
        if (!_tickets.IsValid(token))
            throw new InvalidOperationException("El instalador expiró. Descargue de nuevo desde HOST.");

        var payload = ResolvePayloadAsync().GetAwaiter().GetResult();
        return new HostPrintAgentPackage
        {
            Content = ZipPayload(payload),
            FileName = "HostPrint-runtime.zip",
            IncludesRuntime = true,
            ContentType = "application/zip",
        };
    }

    private async Task<byte[]> ResolveSetupBytesAsync(CancellationToken cancellationToken)
    {
        var fromBlob = await _artifacts.TryGetTemplateSetupAsync(cancellationToken);
        if (fromBlob is { Length: > 0 })
            return fromBlob;

        var setupPath = ResolveSetupPath();
        if (File.Exists(setupPath))
            return await File.ReadAllBytesAsync(setupPath, cancellationToken);

        throw new InvalidOperationException(
            "Falta HostPrintSetup.exe. Publique el instalador en Blob (host-print/templates/) o en HostPrintAgent/setup.");
    }

    private async Task<IReadOnlyList<HostPrintAgentPayloadFile>> ResolvePayloadAsync(
        CancellationToken cancellationToken = default)
    {
        var fromBlob = await _artifacts.TryGetPayloadFilesAsync(cancellationToken);
        if (fromBlob is { Count: > 0 })
            return fromBlob;

        var payloadDirectory = ResolvePayloadDirectory();
        if (!Directory.Exists(payloadDirectory))
            throw new InvalidOperationException("No hay binarios de Host Print en el API ni en Blob.");

        var files = new List<HostPrintAgentPayloadFile>();
        foreach (var file in Directory.EnumerateFiles(payloadDirectory))
        {
            var name = Path.GetFileName(file);
            if (!IsIncludedPayload(name))
                continue;

            files.Add(new HostPrintAgentPayloadFile
            {
                Name = name,
                Content = await File.ReadAllBytesAsync(file, cancellationToken),
            });
        }

        if (files.Count == 0)
            throw new InvalidOperationException("No hay binarios de Host Print en el API ni en Blob.");

        return files;
    }

    private static byte[] ZipPayload(IReadOnlyList<HostPrintAgentPayloadFile> payload)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in payload)
            {
                var entry = zip.CreateEntry(file.Name, CompressionLevel.NoCompression);
                using var stream = entry.Open();
                stream.Write(file.Content);
            }
        }

        return buffer.ToArray();
    }

    private string ResolvePayloadDirectory()
    {
        var configured = _agent.PayloadDirectory;
        if (string.IsNullOrWhiteSpace(configured))
            return Path.Combine(_environment.ContentRootPath, "HostPrintAgent", "payload");

        return Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(_environment.ContentRootPath, configured);
    }

    private string ResolveSetupPath()
    {
        var configured = _agent.SetupPath;
        if (string.IsNullOrWhiteSpace(configured))
            return Path.Combine(_environment.ContentRootPath, "HostPrintAgent", "setup", "HostPrintSetup.exe");

        return Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(_environment.ContentRootPath, configured);
    }

    private static bool IsIncludedPayload(string name) =>
        !PayloadSkipNames.Contains(name)
        && !name.EndsWith(".local.json", StringComparison.OrdinalIgnoreCase)
        && !IsDevPayload(name);

    private static bool IsDevPayload(string name) =>
        name.Contains("development", StringComparison.OrdinalIgnoreCase)
        || name.Contains("HostPrintDev", StringComparison.OrdinalIgnoreCase)
        || name.Contains("ImprimirDev", StringComparison.OrdinalIgnoreCase);
}
