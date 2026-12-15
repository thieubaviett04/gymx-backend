using System.Globalization;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;

namespace GymX.Infrastructure.Repositories;

public sealed class ElectronicContractSnapshotRepository(
    IMemberPackageRepository memberPackageRepository,
    IContractRenewalRepository contractRenewalRepository,
    IContractTransferRepository contractTransferRepository,
    IMemberRepository memberRepository,
    IPackageRepository packageRepository,
    ITrainerRepository trainerRepository,
    IEmployeeRepository employeeRepository,
    IUserRepository userRepository,
    IElectronicContractTemplateBuilder templateBuilder,
    IDateTimeProvider dateTimeProvider) : IElectronicContractSnapshotRepository
{
    public async Task<Result<LoadedContractRegistrationContext>> LoadForMemberPackageAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        var memberPackage = await memberPackageRepository.GetByIdAsync(memberPackageId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<LoadedContractRegistrationContext>(MemberPackageErrors.NotFound);

        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(memberPackage.MemberId, cancellationToken);
        if (memberDetail is null)
            return Result.Failure<LoadedContractRegistrationContext>(MemberErrors.NotFound);

        if (string.IsNullOrWhiteSpace(memberDetail.Email))
            return Result.Failure<LoadedContractRegistrationContext>(ElectronicContractErrors.MemberEmailRequired);

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);
        if (package is null)
            return Result.Failure<LoadedContractRegistrationContext>(PackageErrors.NotFound);

        var trainerName = await ResolveTrainerNameAsync(memberPackage.TrainerId, cancellationToken);
        var isPtPackage = (package.TotalSessions is > 0) || memberPackage.TrainerId.HasValue;
        var basePrice = CalculateOriginalBasePrice(memberPackage.PriceAtPurchase, memberPackage.DiscountPercent, memberPackage.DiscountAmount);
        var finalTotalAmount = memberPackage.PriceAtPurchase + memberPackage.VatAmount;
        var contractNumber = ResolveContractNumber(memberPackage.ContractNumber, memberPackage.Id);
        var contractDate = memberPackage.ContractDate ?? dateTimeProvider.TodayVietnam;

        var snapshot = templateBuilder.BuildRegistrationSnapshot(
            contractNumber, contractDate, memberDetail.MemberCode, memberDetail.FullName, memberDetail.Email,
            memberDetail.PhoneNumber, memberDetail.NationalId,
            BuildMemberAddress(memberDetail.Address, memberDetail.Ward, memberDetail.Province),
            memberDetail.HealthNote, FormatDateOfBirth(memberDetail.DateOfBirth), TranslateGender(memberDetail.Gender),
            package.Name, package.PackageCode, isPtPackage, trainerName,
            memberPackage.StartDate, memberPackage.EndDate, memberPackage.TotalSessions,
            memberPackage.BonusMonths, memberPackage.BonusDays, memberPackage.BonusSessions,
            basePrice, memberPackage.DiscountPercent, memberPackage.DiscountAmount,
            memberPackage.PriceAtPurchase, memberPackage.ApplyVat, memberPackage.VatPercent,
            memberPackage.VatAmount, finalTotalAmount, memberPackage.PromotionName,
            memberPackage.CouponCode, memberPackage.Terms);

        return Result.Success(new LoadedContractRegistrationContext(
            memberPackage, snapshot, memberDetail.Email.Trim(),
            memberDetail.FullName, memberDetail.MemberCode, package.Name));
    }

    public async Task<Result<LoadedContractRenewalContext>> LoadForRenewalTicketAsync(
        Guid renewalTicketId,
        CancellationToken cancellationToken = default)
    {
        var renewalTicket = await contractRenewalRepository.GetByIdAsync(renewalTicketId, cancellationToken);
        return renewalTicket is null
            ? Result.Failure<LoadedContractRenewalContext>(ContractTicketErrors.RenewalNotFound)
            : await LoadForRenewalEntityAsync(renewalTicket, cancellationToken);
    }

    public async Task<Result<LoadedContractRenewalContext>> LoadForRenewalEntityAsync(
        MemberPackageRenewalHistory renewalTicket,
        CancellationToken cancellationToken = default)
    {
        var memberPackage = await memberPackageRepository.GetByIdAsync(renewalTicket.MemberPackageId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<LoadedContractRenewalContext>(MemberPackageErrors.NotFound);

        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(renewalTicket.MemberId, cancellationToken);
        if (memberDetail is null)
            return Result.Failure<LoadedContractRenewalContext>(MemberErrors.NotFound);

        if (string.IsNullOrWhiteSpace(memberDetail.Email))
            return Result.Failure<LoadedContractRenewalContext>(ElectronicContractErrors.MemberEmailRequired);

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);
        if (package is null)
            return Result.Failure<LoadedContractRenewalContext>(PackageErrors.NotFound);

        var trainerName = await ResolveTrainerNameAsync(memberPackage.TrainerId, cancellationToken);
        var isPtPackage = (package.TotalSessions is > 0) || memberPackage.TrainerId.HasValue || renewalTicket.AddedSessions > 0;

        var snapshot = templateBuilder.BuildRenewalSnapshot(
            renewalTicket.TicketCode,
            ResolveContractNumber(memberPackage.ContractNumber, memberPackage.Id),
            renewalTicket.RenewalNumber,
            renewalTicket.ExtensionDate,
            memberDetail.MemberCode,
            memberDetail.FullName,
            memberDetail.Email,
            memberDetail.PhoneNumber,
            memberDetail.NationalId,
            BuildMemberAddress(memberDetail.Address, memberDetail.Ward, memberDetail.Province),
            memberDetail.HealthNote,
            FormatDateOfBirth(memberDetail.DateOfBirth),
            TranslateGender(memberDetail.Gender),
            package.Name,
            package.PackageCode,
            isPtPackage,
            trainerName,
            renewalTicket.PreviousStartDate,
            renewalTicket.PreviousEndDate,
            renewalTicket.NewStartDate,
            renewalTicket.NewEndDate,
            renewalTicket.AddedMonths,
            renewalTicket.AddedDays,
            renewalTicket.AddedSessions,
            renewalTicket.BasePrice,
            renewalTicket.DiscountPercent,
            renewalTicket.DiscountAmount,
            renewalTicket.GetPreVatAmount(),
            renewalTicket.ApplyVat,
            renewalTicket.VatPercent,
            renewalTicket.VatAmount,
            renewalTicket.TotalAmount,
            renewalTicket.Note);

        return Result.Success(new LoadedContractRenewalContext(
            renewalTicket, memberPackage, snapshot, memberDetail.Email.Trim(),
            memberDetail.FullName, memberDetail.MemberCode, package.Name));
    }

    public async Task<Result<LoadedContractTransferContext>> LoadForTransferTicketAsync(
        Guid transferTicketId,
        CancellationToken cancellationToken = default)
    {
        var transferTicket = await contractTransferRepository.GetByIdAsync(transferTicketId, cancellationToken);
        return transferTicket is null
            ? Result.Failure<LoadedContractTransferContext>(ContractTicketErrors.TransferNotFound)
            : await LoadForTransferEntityAsync(transferTicket, cancellationToken);
    }

    public async Task<Result<LoadedContractTransferContext>> LoadForTransferEntityAsync(
        MemberPackageTransferHistory transferTicket,
        CancellationToken cancellationToken = default)
    {
        var sourcePackage = await memberPackageRepository.GetByIdAsync(transferTicket.SourceMemberPackageId, cancellationToken);
        if (sourcePackage is null)
            return Result.Failure<LoadedContractTransferContext>(MemberPackageErrors.NotFound);

        var sourceMember = await memberRepository.GetMemberDetailByIdAsync(transferTicket.SourceMemberId, cancellationToken);
        if (sourceMember is null)
            return Result.Failure<LoadedContractTransferContext>(MemberErrors.NotFound);

        if (string.IsNullOrWhiteSpace(sourceMember.Email))
            return Result.Failure<LoadedContractTransferContext>(ElectronicContractErrors.MemberEmailRequired);

        var targetMember = await memberRepository.GetMemberDetailByIdAsync(transferTicket.TargetMemberId, cancellationToken);
        if (targetMember is null)
            return Result.Failure<LoadedContractTransferContext>(MemberErrors.TargetNotFound);

        if (string.IsNullOrWhiteSpace(targetMember.Email))
            return Result.Failure<LoadedContractTransferContext>(ElectronicContractErrors.SecondaryMemberEmailRequired);

        var package = await packageRepository.GetByIdAsync(sourcePackage.PackageId, cancellationToken);
        if (package is null)
            return Result.Failure<LoadedContractTransferContext>(PackageErrors.NotFound);

        var sourceTrainerName = await ResolveTrainerNameAsync(sourcePackage.TrainerId, cancellationToken);
        var targetTrainerName = transferTicket.TargetTrainerId == sourcePackage.TrainerId
            ? sourceTrainerName
            : await ResolveTrainerNameAsync(transferTicket.TargetTrainerId, cancellationToken);

        var isPtPackage = (package.TotalSessions is > 0) || sourcePackage.TrainerId.HasValue
            || transferTicket.TargetTrainerId.HasValue || (transferTicket.RemainingSessions is > 0);

        var snapshot = templateBuilder.BuildTransferSnapshot(
            transferTicket.TicketCode,
            ResolveContractNumber(sourcePackage.ContractNumber, sourcePackage.Id),
            ResolveContractNumber(transferTicket.NewContractNumber, transferTicket.Id),
            transferTicket.TransferDate,
            sourceMember.MemberCode,
            sourceMember.FullName,
            sourceMember.Email,
            sourceMember.PhoneNumber,
            sourceMember.NationalId,
            BuildMemberAddress(sourceMember.Address, sourceMember.Ward, sourceMember.Province),
            sourceMember.HealthNote,
            targetMember.MemberCode,
            targetMember.FullName,
            targetMember.Email,
            targetMember.PhoneNumber,
            targetMember.NationalId,
            BuildMemberAddress(targetMember.Address, targetMember.Ward, targetMember.Province),
            targetMember.HealthNote,
            package.Name,
            package.PackageCode,
            isPtPackage,
            sourceTrainerName,
            targetTrainerName,
            transferTicket.NewStartDate,
            transferTicket.NewEndDate,
            transferTicket.RemainingDays,
            transferTicket.RemainingSessions,
            transferTicket.TransferFee,
            transferTicket.TrainerUpgradeFee,
            transferTicket.TransferredDebtAmount,
            transferTicket.FeePayer,
            transferTicket.ApplyVat,
            transferTicket.VatPercent,
            transferTicket.VatAmount,
            transferTicket.TotalAmount,
            transferTicket.Note);

        return Result.Success(new LoadedContractTransferContext(
            transferTicket, sourcePackage, snapshot,
            sourceMember.Email.Trim(), sourceMember.FullName, sourceMember.MemberCode,
            targetMember.Email.Trim(), targetMember.FullName, targetMember.MemberCode,
            package.Name));
    }

    private async Task<string?> ResolveTrainerNameAsync(Guid? trainerId, CancellationToken cancellationToken)
    {
        if (!trainerId.HasValue)
            return null;

        var trainer = await trainerRepository.GetByIdAsync(trainerId.Value, cancellationToken);
        if (trainer is null)
            return null;

        var employee = await employeeRepository.GetByIdAsync(trainer.EmployeeId, cancellationToken);
        if (employee is null)
            return null;

        var trainerUser = await userRepository.GetByIdAsync(employee.UserId, cancellationToken);
        return trainerUser?.FullName;
    }

    private static string? FormatDateOfBirth(string? rawDate)
    {
        if (string.IsNullOrWhiteSpace(rawDate))
            return null;

        if (DateOnly.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            return parsedDate.ToString("dd/MM/yyyy");

        if (DateTime.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDateTime))
            return parsedDateTime.ToString("dd/MM/yyyy");

        return rawDate.Trim();
    }

    private static string? TranslateGender(string? rawGender)
    {
        if (string.IsNullOrWhiteSpace(rawGender))
            return null;

        return rawGender.Trim().ToUpperInvariant() switch
        {
            "MALE" or "M" or "NAM" => "Nam",
            "FEMALE" or "F" or "NU" or "NỮ" => "Nữ",
            "OTHER" or "KHAC" or "KHÁC" => "Khác",
            _ => rawGender.Trim()
        };
    }

    private static string? BuildMemberAddress(string? address, string? ward, string? province)
    {
        var segments = new[] { address, ward, province }
            .Where(segment => !string.IsNullOrWhiteSpace(segment))
            .Select(segment => segment!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return segments.Length > 0 ? string.Join(", ", segments) : null;
    }

    private static string ResolveContractNumber(string? existingContractNumber, Guid fallbackEntityId) =>
        string.IsNullOrWhiteSpace(existingContractNumber)
            ? $"HD-{fallbackEntityId.ToString("N")[..8].ToUpperInvariant()}"
            : existingContractNumber;

    private static decimal CalculateOriginalBasePrice(decimal effectivePrice, decimal discountPercent, decimal discountAmount)
    {
        var beforeFixedDiscount = effectivePrice + Math.Max(0m, discountAmount);
        if (discountPercent <= 0m || discountPercent >= 100m)
            return beforeFixedDiscount;

        return Math.Round(beforeFixedDiscount / (1m - (discountPercent / 100m)), 0);
    }
}
