using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Queries.GetCancelPreview;

public sealed class GetCancelPreviewQueryHandler(
    IMemberPackageRepository memberPackageRepository,
    IInvoiceRepository invoiceRepository)
    : IRequestHandler<GetCancelPreviewQuery, Result<CancelPreviewDto>>
{
    public async Task<Result<CancelPreviewDto>> Handle(GetCancelPreviewQuery request, CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(request.MemberPackageId, request.MemberId, cancellationToken);
        if (memberPackage is null)
        {
            return Result.Failure<CancelPreviewDto>(MemberPackageErrors.NotFound);
        }

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var invoices = await invoiceRepository.GetByReferenceIdAsync(memberPackage.Id, cancellationToken);
        var totalPaid = invoices
            .Where(i =>
                string.Equals(i.Status, InvoiceStatus.Paid, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageFreeze, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageTransfer, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageCancellation, StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.TotalAmount);
        var remainingDebt = Math.Max(0m, memberPackage.PriceAtPurchase + memberPackage.VatAmount - totalPaid);
        var usedValue = memberPackage.CalculateUsedValue(todayVn);

        return Result.Success(new CancelPreviewDto
        {
            MemberPackageId = memberPackage.Id,
            PackagePrice = memberPackage.PriceAtPurchase,
            TotalPaid = totalPaid,
            UsedValue = usedValue,
            RemainingDebt = remainingDebt,
            CurrentStatus = memberPackage.Status
        });
    }
}
