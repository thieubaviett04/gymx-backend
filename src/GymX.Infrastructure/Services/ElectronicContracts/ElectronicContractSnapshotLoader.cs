using System.Globalization;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed record LoadedContractRegistrationContext(
    MemberPackage MemberPackage,
    ElectronicContractSnapshot Snapshot,
    string MemberEmail,
    string MemberFullName,
    string MemberCode,
    string PackageName);

public sealed class ElectronicContractSnapshotLoader(
    IMemberPackageRepository memberPackageRepository,
    IMemberRepository memberRepository,
    IPackageRepository packageRepository,
    ITrainerRepository trainerRepository,
    IEmployeeRepository employeeRepository,
    IUserRepository userRepository,
    IElectronicContractTemplateBuilder templateBuilder)
{
    public async Task<Result<LoadedContractRegistrationContext>> LoadForMemberPackageAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        var memberPackage = await memberPackageRepository.GetByIdAsync(memberPackageId, cancellationToken);
        if (memberPackage is null)
        {
            return Result.Failure<LoadedContractRegistrationContext>(MemberPackageErrors.NotFound);
        }

        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(memberPackage.MemberId, cancellationToken);
        if (memberDetail is null)
        {
            return Result.Failure<LoadedContractRegistrationContext>(MemberErrors.NotFound);
        }

        if (string.IsNullOrWhiteSpace(memberDetail.Email))
        {
            return Result.Failure<LoadedContractRegistrationContext>(ElectronicContractErrors.MemberEmailRequired);
        }

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);
        if (package is null)
        {
            return Result.Failure<LoadedContractRegistrationContext>(PackageErrors.NotFound);
        }

        string? trainerName = null;
        if (memberPackage.TrainerId.HasValue)
        {
            var trainer = await trainerRepository.GetByIdAsync(memberPackage.TrainerId.Value, cancellationToken);
            if (trainer is not null)
            {
                var employee = await employeeRepository.GetByIdAsync(trainer.EmployeeId, cancellationToken);
                if (employee is not null)
                {
                    var trainerUser = await userRepository.GetByIdAsync(employee.UserId, cancellationToken);
                    trainerName = trainerUser?.FullName;
                }
            }
        }

        var memberAddress = BuildMemberAddress(memberDetail.Address, memberDetail.Ward, memberDetail.Province);
        var isPtPackage = (package.TotalSessions is > 0) || memberPackage.TrainerId.HasValue;
        var basePrice = CalculateOriginalBasePrice(
            memberPackage.PriceAtPurchase,
            memberPackage.DiscountPercent,
            memberPackage.DiscountAmount);
        var finalTotalAmount = memberPackage.PriceAtPurchase + memberPackage.VatAmount;
        var contractNumber = string.IsNullOrWhiteSpace(memberPackage.ContractNumber)
            ? $"HD-{memberPackage.Id.ToString("N")[..8].ToUpperInvariant()}"
            : memberPackage.ContractNumber;
        var contractDate = memberPackage.ContractDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var snapshot = templateBuilder.BuildRegistrationSnapshot(
            contractNumber: contractNumber,
            contractDate: contractDate,
            memberCode: memberDetail.MemberCode,
            memberFullName: memberDetail.FullName,
            memberEmail: memberDetail.Email,
            memberPhone: memberDetail.PhoneNumber,
            memberNationalId: memberDetail.NationalId,
            memberAddress: memberAddress,
            memberHealthNote: memberDetail.HealthNote,
            memberDateOfBirth: FormatDateOfBirth(memberDetail.DateOfBirth),
            memberGender: TranslateGender(memberDetail.Gender),
            packageName: package.Name,
            packageCode: package.PackageCode,
            isPtPackage: isPtPackage,
            trainerName: trainerName,
            startDate: memberPackage.StartDate,
            endDate: memberPackage.EndDate,
            totalSessions: memberPackage.TotalSessions,
            bonusMonths: memberPackage.BonusMonths,
            bonusDays: memberPackage.BonusDays,
            bonusSessions: memberPackage.BonusSessions,
            basePrice: basePrice,
            discountPercent: memberPackage.DiscountPercent,
            discountAmount: memberPackage.DiscountAmount,
            effectivePrice: memberPackage.PriceAtPurchase,
            applyVat: memberPackage.ApplyVat,
            vatPercent: memberPackage.VatPercent,
            vatAmount: memberPackage.VatAmount,
            finalTotalAmount: finalTotalAmount,
            promotionName: memberPackage.PromotionName,
            couponCode: memberPackage.CouponCode,
            additionalTerms: memberPackage.Terms);

        return Result.Success(new LoadedContractRegistrationContext(
            MemberPackage: memberPackage,
            Snapshot: snapshot,
            MemberEmail: memberDetail.Email.Trim(),
            MemberFullName: memberDetail.FullName,
            MemberCode: memberDetail.MemberCode,
            PackageName: package.Name));
    }

    private static string? FormatDateOfBirth(string? rawDate)
    {
        if (string.IsNullOrWhiteSpace(rawDate))
        {
            return null;
        }

        if (DateOnly.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return parsedDate.ToString("dd/MM/yyyy");
        }

        if (DateTime.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDateTime))
        {
            return parsedDateTime.ToString("dd/MM/yyyy");
        }

        return rawDate.Trim();
    }

    private static string? TranslateGender(string? rawGender)
    {
        if (string.IsNullOrWhiteSpace(rawGender))
        {
            return null;
        }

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

    private static decimal CalculateOriginalBasePrice(
        decimal effectivePrice,
        decimal discountPercent,
        decimal discountAmount)
    {
        var beforeFixedDiscount = effectivePrice + Math.Max(0m, discountAmount);
        if (discountPercent <= 0m || discountPercent >= 100m)
        {
            return beforeFixedDiscount;
        }

        return Math.Round(beforeFixedDiscount / (1m - (discountPercent / 100m)), 0);
    }
}
