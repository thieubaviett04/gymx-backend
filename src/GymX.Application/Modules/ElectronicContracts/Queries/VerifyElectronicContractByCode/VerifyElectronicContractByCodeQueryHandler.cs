using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.VerifyElectronicContractByCode;

public sealed class VerifyElectronicContractByCodeQueryHandler(
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractTemplateBuilder templateBuilder)
    : IRequestHandler<VerifyElectronicContractByCodeQuery, Result<ContractVerificationResultDto>>
{
    public async Task<Result<ContractVerificationResultDto>> Handle(
        VerifyElectronicContractByCodeQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ContractNumber))
            return Result.Failure<ContractVerificationResultDto>(ElectronicContractErrors.NotFound);

        var contract = await electronicContractRepository.GetByContractNumberAsync(request.ContractNumber, cancellationToken);
        if (contract is null)
        {
            return Result.Success(new ContractVerificationResultDto
            {
                IsValid = false,
                VerificationMode = ElectronicContractVerificationMode.ContractCode,
                Status = ElectronicContractVerificationStatus.NotFound,
                Message = $"Không tìm thấy hợp đồng điện tử nào mang mã {request.ContractNumber.Trim()} trong hệ thống GymX.",
                HasDigitalSignature = false,
                IsCryptographicallyValid = false,
                MatchesConfiguredCertificate = false,
                MatchesDatabaseRecord = false,
                ContractNumber = request.ContractNumber.Trim()
            });
        }

        var snapshot = templateBuilder.DeserializeSnapshot(contract.ContractSnapshotJson);
        var isSigned = contract.IsSigned();

        return Result.Success(new ContractVerificationResultDto
        {
            IsValid = isSigned,
            VerificationMode = ElectronicContractVerificationMode.ContractCode,
            Status = isSigned ? ElectronicContractVerificationStatus.ValidRecord : contract.Status,
            Message = isSigned
                ? "Hợp đồng hợp lệ và đã được niêm phong bằng chữ ký số X.509 trên hệ thống GymX. Tải lên tệp PDF để đối chiếu toàn vẹn từng byte."
                : "Hợp đồng đã được khởi tạo nhưng hội viên chưa hoàn tất ký số điện tử.",
            HasDigitalSignature = isSigned,
            IsCryptographicallyValid = isSigned,
            MatchesConfiguredCertificate = isSigned,
            MatchesDatabaseRecord = true,
            StoredHashSha256 = contract.DocumentHashSha256,
            ContractNumber = contract.ContractNumber,
            DocumentType = contract.DocumentType,
            MemberFullName = snapshot?.MemberFullName,
            SecondaryMemberFullName = snapshot?.SecondaryMemberFullName,
            PackageName = snapshot?.PackageName,
            SignedAtUtc = contract.SignedAtUtc,
            CertificateSubject = contract.CertificateSubject,
            CertificateIssuer = contract.CertificateIssuer,
            CertificateThumbprint = contract.CertificateThumbprint,
            CertificateSerialNumber = contract.CertificateSerialNumber,
            SignatureAlgorithm = contract.SignatureAlgorithm
        });
    }
}
