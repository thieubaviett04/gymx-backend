namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public interface IPrivateContractStorage
{
    Task<string> SaveContractPdfAsync(
        string contractNumber,
        Guid contractId,
        byte[] pdfBytes,
        CancellationToken cancellationToken = default);

    Task<string> SaveSignatureImageAsync(
        string contractNumber,
        Guid contractId,
        byte[] pngBytes,
        CancellationToken cancellationToken = default,
        string? roleSuffix = null);

    Task<byte[]?> ReadFileAsync(string relativeStoragePath, CancellationToken cancellationToken = default);
}
