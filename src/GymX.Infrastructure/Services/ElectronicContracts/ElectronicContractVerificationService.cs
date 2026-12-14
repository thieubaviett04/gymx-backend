using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ElectronicContractVerificationService(
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractTemplateBuilder templateBuilder,
    IPdfDigitalSigner digitalSigner)
{
    public async Task<Result<ContractVerificationResultDto>> VerifyByContractNumberAsync(
        string contractNumber,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(contractNumber))
        {
            return Result.Failure<ContractVerificationResultDto>(ElectronicContractErrors.NotFound);
        }

        var contract = await electronicContractRepository.GetByContractNumberAsync(contractNumber, cancellationToken);
        if (contract is null)
        {
            return Result.Success(new ContractVerificationResultDto
            {
                IsValid = false,
                VerificationMode = "CONTRACT_CODE",
                Status = "NOT_FOUND",
                Message = $"Không tìm thấy hợp đồng điện tử nào mang mã {contractNumber.Trim()} trong hệ thống GymX.",
                HasDigitalSignature = false,
                IsCryptographicallyValid = false,
                MatchesConfiguredCertificate = false,
                MatchesDatabaseRecord = false,
                ContractNumber = contractNumber.Trim()
            });
        }

        var snapshot = templateBuilder.DeserializeSnapshot(contract.ContractSnapshotJson);
        var isSigned = contract.IsSigned();

        return Result.Success(new ContractVerificationResultDto
        {
            IsValid = isSigned,
            VerificationMode = "CONTRACT_CODE",
            Status = isSigned ? "VALID_RECORD" : contract.Status,
            Message = isSigned
                ? "Hợp đồng hợp lệ và đã được niêm phong bằng chữ ký số X.509 trên hệ thống GymX. Tải lên tệp PDF để đối chiếu toàn vẹn từng byte."
                : "Hợp đồng đã được khởi tạo nhưng hội viên chưa hoàn tất ký số điện tử.",
            HasDigitalSignature = isSigned,
            IsCryptographicallyValid = isSigned,
            MatchesConfiguredCertificate = isSigned,
            MatchesDatabaseRecord = true,
            StoredHashSha256 = contract.DocumentHashSha256,
            ContractNumber = contract.ContractNumber,
            MemberFullName = snapshot?.MemberFullName,
            PackageName = snapshot?.PackageName,
            SignedAtUtc = contract.SignedAtUtc,
            CertificateSubject = contract.CertificateSubject,
            CertificateIssuer = contract.CertificateIssuer,
            CertificateThumbprint = contract.CertificateThumbprint,
            CertificateSerialNumber = contract.CertificateSerialNumber,
            SignatureAlgorithm = contract.SignatureAlgorithm
        });
    }

    public async Task<Result<ContractVerificationResultDto>> VerifyUploadedPdfAsync(
        byte[] pdfBytes,
        CancellationToken cancellationToken = default)
    {
        if (pdfBytes is null || pdfBytes.Length < 5 || pdfBytes.Length > ElectronicContractDefaults.MaxVerifyPdfBytes)
        {
            return Result.Failure<ContractVerificationResultDto>(ElectronicContractErrors.InvalidPdfFile);
        }

        var isPdfHeader = pdfBytes[0] == '%' && pdfBytes[1] == 'P' && pdfBytes[2] == 'D' && pdfBytes[3] == 'F';
        if (!isPdfHeader)
        {
            return Result.Failure<ContractVerificationResultDto>(ElectronicContractErrors.InvalidPdfFile);
        }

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
            status = "VALID";
            message = "Hợp đồng hợp lệ và nguyên vẹn 100%: Chữ ký số X.509 hợp lệ và mã băm SHA-256 khớp tuyệt đối với bản gốc trên hệ thống GymX.";
        }
        else if (!cryptoVerification.HasDigitalSignature)
        {
            status = "UNSIGNED_OR_INVALID";
            message = cryptoVerification.FailureReason ?? "Tệp PDF không chứa chữ ký số X.509 hợp lệ.";
        }
        else if (!cryptoVerification.IsCryptographicallyValid)
        {
            status = "TAMPERED";
            message = cryptoVerification.FailureReason ?? "Cảnh báo: Tệp PDF đã bị chỉnh sửa sau khi ký số, chữ ký mật mã không còn hợp lệ.";
        }
        else if (!cryptoVerification.MatchesConfiguredCertificate)
        {
            status = "UNTRUSTED_CERTIFICATE";
            message = "Cảnh báo: Chữ ký số trong tệp PDF không thuộc chứng thư số X.509 chính thức của GymX.";
        }
        else
        {
            status = "HASH_MISMATCH";
            message = "Cảnh báo: Mã băm SHA-256 của tệp PDF không trùng khớp với bất kỳ bản hợp đồng gốc nào được lưu trên hệ thống GymX.";
        }

        return Result.Success(new ContractVerificationResultDto
        {
            IsValid = isCompletelyValid,
            VerificationMode = "PDF_FILE",
            Status = status,
            Message = message,
            HasDigitalSignature = cryptoVerification.HasDigitalSignature,
            IsCryptographicallyValid = cryptoVerification.IsCryptographicallyValid,
            MatchesConfiguredCertificate = cryptoVerification.MatchesConfiguredCertificate,
            MatchesDatabaseRecord = matchesDatabase,
            ComputedHashSha256 = cryptoVerification.ComputedHashSha256,
            StoredHashSha256 = matchedContract?.DocumentHashSha256,
            ContractNumber = matchedContract?.ContractNumber,
            MemberFullName = snapshot?.MemberFullName,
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
