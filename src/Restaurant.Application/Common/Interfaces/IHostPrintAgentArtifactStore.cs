namespace Restaurant.Application.Common.Interfaces;

public sealed class HostPrintAgentPayloadFile
{
    public required string Name { get; init; }

    public required byte[] Content { get; init; }
}

/// <summary>
/// Plantillas fijas e instaladores temporales en Azure Blob.
/// Si no hay storage, el API usa disco y el GET clásico.
/// </summary>
public interface IHostPrintAgentArtifactStore
{
    Task<byte[]?> TryGetTemplateSetupAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HostPrintAgentPayloadFile>?> TryGetPayloadFilesAsync(
        CancellationToken cancellationToken = default);

    Task<string?> TryUploadInstallFileAsync(
        string token,
        string fileName,
        byte[] content,
        string contentType,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default);
}
