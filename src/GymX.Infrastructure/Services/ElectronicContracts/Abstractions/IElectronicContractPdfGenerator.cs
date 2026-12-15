using GymX.Application.Common.Interfaces.ElectronicContracts;

namespace GymX.Infrastructure.Services.ElectronicContracts.Abstractions;

public sealed record ElectronicContractPdfRenderRequest(
    ElectronicContractSnapshot Snapshot,
    byte[] CustomerSignaturePngBytes,
    DateTime SignedAtVn,
    DateTime OtpVerifiedAtVn,
    string SignerIpAddress,
    string VerifyUrl,
    string CertificateSubject,
    string CertificateSerialNumber,
    byte[]? SecondaryCustomerSignaturePngBytes = null,
    DateTime? SecondaryOtpVerifiedAtVn = null,
    DateTime? PrimarySignedAtVn = null,
    DateTime? SecondarySignedAtVn = null);

public interface IElectronicContractPdfGenerator
{
    byte[] GenerateContractPdf(ElectronicContractPdfRenderRequest request);
}
