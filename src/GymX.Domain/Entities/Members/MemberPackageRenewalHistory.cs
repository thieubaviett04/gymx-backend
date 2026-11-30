using GymX.Domain.Common.Models;

namespace GymX.Domain.Entities.Members;

public class MemberPackageRenewalHistory : EntityAuditBase
{
    public Guid MemberPackageId { get; private set; }
    public int RenewalNumber { get; private set; }
    public DateOnly PreviousEndDate { get; private set; }
    public DateOnly NewEndDate { get; private set; }
    public int AddedMonths { get; private set; }
    public int AddedDays { get; private set; }
    public int AddedSessions { get; private set; }
    public decimal RenewalFee { get; private set; }
    public string? ReceiptCode { get; private set; }
    public string? Note { get; private set; }
    public string? CreatedByName { get; private set; }

    protected MemberPackageRenewalHistory() { }

    public static MemberPackageRenewalHistory Create(
        Guid memberPackageId,
        int renewalNumber,
        DateOnly previousEndDate,
        DateOnly newEndDate,
        int addedMonths,
        int addedDays,
        int addedSessions,
        decimal renewalFee,
        string? receiptCode,
        string? note,
        string? createdByName = null)
    {
        return new MemberPackageRenewalHistory
        {
            MemberPackageId = memberPackageId,
            RenewalNumber = renewalNumber,
            PreviousEndDate = previousEndDate,
            NewEndDate = newEndDate,
            AddedMonths = addedMonths,
            AddedDays = addedDays,
            AddedSessions = addedSessions,
            RenewalFee = renewalFee,
            ReceiptCode = receiptCode,
            Note = note,
            CreatedByName = createdByName
        };
    }
}

