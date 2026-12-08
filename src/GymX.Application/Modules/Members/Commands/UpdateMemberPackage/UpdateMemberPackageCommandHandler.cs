using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.UpdateMemberPackage;

public class UpdateMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        UpdateMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("Member.NotFound", "Không tìm thấy hội viên."));
        }

        var memberPackage = await memberPackageRepository.GetByIdAsync(command.PackageId, cancellationToken);
        if (memberPackage is null || memberPackage.MemberId != command.MemberId)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy gói tập của hội viên."));
        }

        var isPendingPayment = memberPackage.Status == MemberPackageStatus.PendingPayment;

        if (command.StartDate.HasValue && command.StartDate.Value != memberPackage.StartDate)
        {
            var oldStart = memberPackage.StartDate;
            var newStart = command.StartDate.Value;
            var durationDays = (memberPackage.EndDate.ToDateTime(TimeOnly.MinValue) - oldStart.ToDateTime(TimeOnly.MinValue)).Days;
            if (durationDays < 0) durationDays = 30;

            memberPackage.StartDate = newStart;
            memberPackage.EndDate = newStart.AddDays(durationDays);
        }

        if (command.TrainerId.HasValue)
        {
            memberPackage.AssignTrainer(command.TrainerId.Value == Guid.Empty ? null : command.TrainerId);
        }

        if (command.SalesEmployeeId.HasValue)
        {
            memberPackage.SalesEmployeeId = command.SalesEmployeeId.Value == Guid.Empty ? null : command.SalesEmployeeId;
        }

        if (command.ContractDate.HasValue)
        {
            memberPackage.ContractDate = command.ContractDate.Value;
        }

        if (command.CustomerSignedDate.HasValue)
        {
            memberPackage.CustomerSignedDate = command.CustomerSignedDate.Value;
        }

        if (command.BonusMonths.HasValue)
        {
            memberPackage.BonusMonths = Math.Max(0, command.BonusMonths.Value);
        }

        if (command.BonusDays.HasValue)
        {
            memberPackage.BonusDays = Math.Max(0, command.BonusDays.Value);
        }

        if (command.BonusSessions.HasValue)
        {
            memberPackage.BonusSessions = Math.Max(0, command.BonusSessions.Value);
            if (memberPackage.TotalSessions.HasValue)
            {
                var baseSessions = memberPackage.TotalSessions.Value;
                memberPackage.TotalSessions = baseSessions;
                memberPackage.RemainingCheckins = Math.Max(0, memberPackage.TotalSessions.Value - (memberPackage.UsedSessions ?? 0));
            }
        }

        if (!string.IsNullOrWhiteSpace(command.Terms))
        {
            memberPackage.Terms = command.Terms;
        }

        if (command.Note != null)
        {
            memberPackage.NoteForAdmin = command.Note;
        }

        if (isPendingPayment)
        {
            if (command.DiscountPercent.HasValue)
            {
                memberPackage.DiscountPercent = Math.Clamp(command.DiscountPercent.Value, 0m, 100m);
            }

            if (command.DiscountAmount.HasValue)
            {
                memberPackage.DiscountAmount = Math.Max(0m, command.DiscountAmount.Value);
            }

            if (command.CouponCode != null)
            {
                memberPackage.CouponCode = string.IsNullOrWhiteSpace(command.CouponCode) ? null : command.CouponCode;
            }

            if (command.PromotionName != null)
            {
                memberPackage.PromotionName = string.IsNullOrWhiteSpace(command.PromotionName) ? null : command.PromotionName;
            }

            if (command.ApplyVat.HasValue)
            {
                memberPackage.ApplyVat = command.ApplyVat.Value;
                if (command.ApplyVat.Value)
                {
                    var vatPercent = command.VatPercent ?? (memberPackage.VatPercent > 0 ? memberPackage.VatPercent : 10m);
                    memberPackage.VatPercent = vatPercent;
                    var basePrice = Math.Max(0m, memberPackage.PriceAtPurchase - memberPackage.DiscountAmount);
                    memberPackage.VatAmount = Math.Round(basePrice * (vatPercent / 100m), 2);
                }
                else
                {
                    memberPackage.VatPercent = 0m;
                    memberPackage.VatAmount = 0m;
                }
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var contractRef = string.IsNullOrWhiteSpace(memberPackage.ContractNumber) ? "gói tập" : memberPackage.ContractNumber;
        await notificationService.NotifyActivityAsync(
            "Cập nhật hợp đồng gói tập",
            $"đã cập nhật hợp đồng {contractRef} ({member.MemberCode}).",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        var packages = await memberPackageRepository.GetPackagesByMemberIdAsync(member.Id, cancellationToken);
        var dto = packages.FirstOrDefault(p => p.Id == memberPackage.Id);
        if (dto != null)
        {
            return Result.Success(dto);
        }

        return Result.Success(new MemberPackageDetailDto
        {
            Id = memberPackage.Id,
            PackageId = memberPackage.PackageId,
            PackageName = "",
            PackageCode = "",
            Status = memberPackage.Status,
            StartDate = memberPackage.StartDate.ToString("yyyy-MM-dd"),
            EndDate = memberPackage.EndDate.ToString("yyyy-MM-dd"),
            TotalSessions = memberPackage.TotalSessions,
            UsedSessions = memberPackage.UsedSessions,
            RemainingSessions = memberPackage.RemainingCheckins,
            Price = memberPackage.PriceAtPurchase,
            ContractNumber = memberPackage.ContractNumber,
            ContractDate = memberPackage.ContractDate?.ToString("yyyy-MM-dd"),
            DiscountPercent = memberPackage.DiscountPercent,
            DiscountAmount = memberPackage.DiscountAmount,
            BonusMonths = memberPackage.BonusMonths,
            BonusDays = memberPackage.BonusDays,
            BonusSessions = memberPackage.BonusSessions,
            SalesEmployeeId = memberPackage.SalesEmployeeId,
            CustomerSignedDate = memberPackage.CustomerSignedDate?.ToString("yyyy-MM-dd"),
            Terms = memberPackage.Terms,
            Note = memberPackage.NoteForAdmin,
            CreatedDate = memberPackage.CreatedDate,
        });
    }
}
