using GymX.Domain.Common.Models;

namespace GymX.Domain.Entities.Members;

public class MemberPackageFreezeHistory : EntityAuditBase
{
    public Guid MemberPackageId { get; private set; }
    public int FreezeNumber { get; private set; }
    public DateOnly FreezeStartDate { get; private set; }
    public DateOnly ResumeDate { get; private set; }
    public DateOnly? ActualResumeDate { get; private set; }
    public int FreezeDays { get; private set; }
    public decimal FreezeFee { get; private set; }
    public string? ReceiptCode { get; private set; }
    public string? Reason { get; private set; }
    public string? Note { get; private set; }
    public string Status { get; private set; } = "Đang bảo lưu";

    protected MemberPackageFreezeHistory() { }

    public static MemberPackageFreezeHistory Create(
        Guid memberPackageId,
        int freezeNumber,
        DateOnly freezeStartDate,
        DateOnly resumeDate,
        decimal freezeFee,
        string? receiptCode,
        string? reason,
        string? note)
    {
        return new MemberPackageFreezeHistory
        {
            MemberPackageId = memberPackageId,
            FreezeNumber = freezeNumber,
            FreezeStartDate = freezeStartDate,
            ResumeDate = resumeDate,
            FreezeDays = Math.Max(0, resumeDate.DayNumber - freezeStartDate.DayNumber),
            FreezeFee = freezeFee,
            ReceiptCode = receiptCode,
            Reason = reason,
            Note = note,
            Status = "Đang bảo lưu"
        };
    }

    public void Complete(DateOnly actualResumeDate)
    {
        ActualResumeDate = actualResumeDate;
        Status = "Đã kết thúc";
    }

    public void Cancel()
    {
        Status = "Đã hủy";
    }
}

