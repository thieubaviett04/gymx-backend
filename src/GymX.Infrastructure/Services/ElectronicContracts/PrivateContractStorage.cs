using System.Text.RegularExpressions;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed partial class PrivateContractStorage(IOptions<DigitalSigningOptions> options) : IPrivateContractStorage
{
    private readonly string _storageRoot = ResolveStorageRoot(options.Value.PrivateStorageRoot);

    [GeneratedRegex("[^a-zA-Z0-9-_]")]
    private static partial Regex SafeFileSegmentRegex();

    public async Task<string> SaveContractPdfAsync(
        string contractNumber,
        Guid contractId,
        byte[] pdfBytes,
        CancellationToken cancellationToken = default)
    {
        var contractsDirectory = Path.Combine(_storageRoot, "contracts");
        Directory.CreateDirectory(contractsDirectory);

        var safeCode = SanitizeSegment(contractNumber);
        var fileName = $"{safeCode}_{contractId:N}.pdf";
        var fullPath = Path.Combine(contractsDirectory, fileName);

        await File.WriteAllBytesAsync(fullPath, pdfBytes, cancellationToken);
        return $"contracts/{fileName}";
    }

    public async Task<string> SaveSignatureImageAsync(
        string contractNumber,
        Guid contractId,
        byte[] pngBytes,
        CancellationToken cancellationToken = default,
        string? roleSuffix = null)
    {
        var signaturesDirectory = Path.Combine(_storageRoot, "contracts", "signatures");
        Directory.CreateDirectory(signaturesDirectory);

        var safeCode = SanitizeSegment(contractNumber);
        var suffixSegment = string.IsNullOrWhiteSpace(roleSuffix)
            ? "sig"
            : $"{SanitizeSegment(roleSuffix.ToLowerInvariant())}_sig";
        var fileName = $"{safeCode}_{contractId:N}_{suffixSegment}.png";
        var fullPath = Path.Combine(signaturesDirectory, fileName);

        await File.WriteAllBytesAsync(fullPath, pngBytes, cancellationToken);
        return $"contracts/signatures/{fileName}";
    }

    public async Task<byte[]?> ReadFileAsync(
        string relativeStoragePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(relativeStoragePath))
        {
            return null;
        }

        var normalizedRelative = relativeStoragePath
            .TrimStart('/', '\\')
            .Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);

        var combinedPath = Path.GetFullPath(Path.Combine(_storageRoot, normalizedRelative));
        var normalizedRoot = Path.GetFullPath(_storageRoot);

        if (!combinedPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!File.Exists(combinedPath))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(combinedPath, cancellationToken);
    }

    private static string ResolveStorageRoot(string configuredRoot)
    {
        var root = string.IsNullOrWhiteSpace(configuredRoot) ? "storage" : configuredRoot.Trim();
        return Path.IsPathRooted(root)
            ? root
            : Path.Combine(Directory.GetCurrentDirectory(), root);
    }

    private static string SanitizeSegment(string value)
    {
        var sanitized = SafeFileSegmentRegex().Replace(value.Trim(), "_");
        return string.IsNullOrWhiteSpace(sanitized) ? "contract" : sanitized;
    }
}
