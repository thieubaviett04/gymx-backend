namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public sealed record ElectronicContractPdfRenderRequest(
    ElectronicContractSnapshot Snapshot,
    byte[] CustomerSignaturePngBytes,
    DateTime SignedAtVn,
    DateTime OtpVerifiedAtVn,
    string SignerIpAddress,
    string VerifyUrl,
    string CertificateSubject,
    string CertificateSerialNumber);

public interface IElectronicContractPdfGenerator
{
    byte[] GenerateContractPdf(ElectronicContractPdfRenderRequest request);
}
