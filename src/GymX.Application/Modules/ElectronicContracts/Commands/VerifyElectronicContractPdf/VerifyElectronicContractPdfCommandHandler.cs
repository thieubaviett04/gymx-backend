using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.VerifyElectronicContractPdf;

public sealed class VerifyElectronicContractPdfCommandHandler(
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractTemplateBuilder templateBuilder,
    IPdfDigitalSigner digitalSigner)
    : IRequestHandler<VerifyElectronicContractPdfCommand, Result<ContractVerificationResultDto>>
{
    public async Task<Result<ContractVerificationResultDto>> Handle(
        VerifyElectronicContractPdfCommand request,
        CancellationToken cancellationToken)
    {
        var pdfBytes = request.PdfBytes;
        if (!ElectronicContract.IsValidPdfPayload(pdfBytes))
            return Result.Failure<ContractVerificationResultDto>(ElectronicContractErrors.InvalidPdfFile);

        var cryptoVerification = digitalSigner.VerifyPdf(pdfBytes);
        var matchedContract = await electronicContractRepository.GetByDocumentHashAsync(
            cryptoVerification.ComputedHashSha256,
            cancellationToken);

        var snapshot = matchedContract is not null
            ? templateBuilder.DeserializeSnapshot(matchedContract.ContractSnapshotJson)
            : null;

        var matchesDatabase = matchedContract is not null &&
            matchedContract.IsSigned() &&
            string.Equals(
                matchedContract.DocumentHashSha256,
                cryptoVerification.ComputedHashSha256,
                StringComparison.OrdinalIgnoreCase);

        var isCompletelyValid = cryptoVerification.HasDigitalSignature &&
            cryptoVerification.IsCryptographicallyValid &&
            cryptoVerification.MatchesConfiguredCertificate &&
            matchesDatabase;

        string status;
        string message;

        if (isCompletelyValid)
        {
            status = ElectronicContractVerificationStatus.Valid;
            message = "Hợp đồng hợp lệ và nguyên vẹn 100%: Chữ ký số X.509 hợp lệ và mã băm SHA-256 khớp tuyệt đối với bản gốc trên hệ thống GymX.";
        }
        else if (!cryptoVerification.HasDigitalSignature)
        {
            status = ElectronicContractVerificationStatus.UnsignedOrInvalid;
            message = cryptoVerification.FailureReason ?? "Tệp PDF không chứa chữ ký số X.509 hợp lệ.";
        }
        else if (!cryptoVerification.IsCryptographicallyValid)
        {
            status = ElectronicContractVerificationStatus.Tampered;
            message = cryptoVerification.FailureReason ?? "Cảnh báo: Tệp PDF đã bị chỉnh sửa sau khi ký số, chữ ký mật mã không còn hợp lệ.";
        }
        else if (!cryptoVerification.MatchesConfiguredCertificate)
        {
            status = ElectronicContractVerificationStatus.UntrustedCertificate;
            message = "Cảnh báo: Chữ ký số trong tệp PDF không thuộc chứng thư số X.509 chính thức của GymX.";
        }
        else
        {
            status = ElectronicContractVerificationStatus.HashMismatch;
            message = "Cảnh báo: Mã băm SHA-256 của tệp PDF không trùng khớp với bất kỳ bản hợp đồng gốc nào được lưu trên hệ thống GymX.";
        }

        return Result.Success(new ContractVerificationResultDto
        {
            IsValid = isCompletelyValid,
            VerificationMode = ElectronicContractVerificationMode.PdfFile,
            Status = status,
            Message = message,
            HasDigitalSignature = cryptoVerification.HasDigitalSignature,
            IsCryptographicallyValid = cryptoVerification.IsCryptographicallyValid,
            MatchesConfiguredCertificate = cryptoVerification.MatchesConfiguredCertificate,
            MatchesDatabaseRecord = matchesDatabase,
            ComputedHashSha256 = cryptoVerification.ComputedHashSha256,
            StoredHashSha256 = matchedContract?.DocumentHashSha256,
            ContractNumber = matchedContract?.ContractNumber,
            DocumentType = matchedContract?.DocumentType,
            MemberFullName = snapshot?.MemberFullName,
            SecondaryMemberFullName = snapshot?.SecondaryMemberFullName,
            PackageName = snapshot?.PackageName,
            SignedAtUtc = matchedContract?.SignedAtUtc ?? cryptoVerification.SignedAtUtc,
            CertificateSubject = cryptoVerification.CertificateSubject ?? matchedContract?.CertificateSubject,
            CertificateIssuer = cryptoVerification.CertificateIssuer ?? matchedContract?.CertificateIssuer,
            CertificateThumbprint = cryptoVerification.CertificateThumbprint ?? matchedContract?.CertificateThumbprint,
            CertificateSerialNumber = cryptoVerification.CertificateSerialNumber ?? matchedContract?.CertificateSerialNumber,
            SignatureAlgorithm = matchedContract?.SignatureAlgorithm ?? ElectronicContractDefaults.SignatureAlgorithm
        });
    }
}
