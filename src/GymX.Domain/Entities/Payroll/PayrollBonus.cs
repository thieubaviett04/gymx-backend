using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Payroll;

namespace GymX.Domain.Entities.Payroll;

public class PayrollBonus : EntityAuditBase
{
    public Guid EmployeeId { get; private set; }
    public int Month { get; private set; }
    public int Year { get; private set; }
    public string BonusType { get; private set; } = PayrollBonusTypes.Kpi;
    public decimal Amount { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public Guid? PayrollPeriodId { get; private set; }

    protected PayrollBonus() { }

    public static PayrollBonus Create(
        Guid employeeId,
        int month,
        int year,
        string bonusType,
        decimal amount,
        Guid? payrollPeriodId = null)
    {
        var normalizedType = PayrollBonusTypes.Normalize(bonusType);
        return new PayrollBonus
        {
            EmployeeId = employeeId,
            Month = month,
            Year = year,
            BonusType = normalizedType,
            Amount = amount < 0 ? 0 : amount,
            Reason = PayrollBonusTypes.GetDefaultReason(normalizedType),
            PayrollPeriodId = payrollPeriodId
        };
    }

    public void Update(decimal amount, string bonusType)
    {
        var normalizedType = PayrollBonusTypes.Normalize(bonusType);
        Amount = amount < 0 ? 0 : amount;
        BonusType = normalizedType;
        Reason = PayrollBonusTypes.GetDefaultReason(normalizedType);
    }

    public void AssignPayrollPeriod(Guid payrollPeriodId)
    {
        PayrollPeriodId = payrollPeriodId;
    }
}
