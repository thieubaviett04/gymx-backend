using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.RequestContractOtp;

public sealed class RequestContractOtpCommandHandler(
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractTokenService tokenService,
    IElectronicContractTemplateBuilder templateBuilder,
    IContractOtpService otpService,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RequestContractOtpCommand, Result<ContractOtpResponseDto>>
{
    public async Task<Result<ContractOtpResponseDto>> Handle(
        RequestContractOtpCommand request,
        CancellationToken cancellationToken)
    {
        var tokenHash = tokenService.HashToken(request.SigningToken);
        var contract = await electronicContractRepository.GetBySigningTokenHashAsync(tokenHash, cancellationToken);
        var signerRole = contract?.ResolveSignerRoleByTokenHash(tokenHash);
        if (contract is null || signerRole is null)
            return Result.Failure<ContractOtpResponseDto>(ElectronicContractErrors.InvalidSigningToken);

        if (contract.IsCancelled())
            return Result.Failure<ContractOtpResponseDto>(ElectronicContractErrors.ContractCancelled);

        if (contract.IsSigned())
            return Result.Failure<ContractOtpResponseDto>(ElectronicContractErrors.CannotResendForSignedContract);

        if (contract.IsSignerAlreadySigned(signerRole))
            return Result.Failure<ContractOtpResponseDto>(ElectronicContractErrors.SignerAlreadySigned);

        var nowUtc = dateTimeProvider.UtcNow;
        if (contract.IsTokenExpiredForRole(signerRole, nowUtc))
        {
            if (contract.AreAllPendingTokensExpired(nowUtc))
            {
                contract.MarkExpired();
                electronicContractRepository.Update(contract);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return Result.Failure<ContractOtpResponseDto>(ElectronicContractErrors.SigningTokenExpired);
        }

        var snapshot = templateBuilder.DeserializeSnapshot(contract.ContractSnapshotJson);
        var signerFullName = string.Equals(signerRole, ElectronicContractSignerRole.Secondary, StringComparison.OrdinalIgnoreCase)
            ? (snapshot?.SecondaryMemberFullName ?? "Hội viên nhận chuyển nhượng")
            : (snapshot?.MemberFullName ?? "Hội viên GymX");

        var otpResult = await otpService.IssueOtpAsync(
            contract.Id,
            contract.ContractNumber,
            signerFullName,
            contract.GetSignerEmail(signerRole),
            cancellationToken,
            signerRole,
            contract.DocumentType);

        return otpResult.IsSuccess
            ? Result.Success(new ContractOtpResponseDto
            {
                MaskedEmail = otpResult.Value.MaskedEmail,
                ExpiresAtUtc = otpResult.Value.ExpiresAtUtc,
                CooldownSeconds = otpResult.Value.CooldownSeconds
            })
            : Result.Failure<ContractOtpResponseDto>(otpResult.Error);
    }
}
