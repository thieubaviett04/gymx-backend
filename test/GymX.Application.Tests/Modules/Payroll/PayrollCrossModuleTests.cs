using System.Reflection;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payroll.Commands.LockPayrollPeriod;
using GymX.Application.Modules.Payroll.Commands.UnlockPayrollPeriod;
using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Application.Modules.Payroll.Queries.GetMonthlyAttendanceSummary;
using GymX.Application.Modules.Payroll.Queries.GetMyPayslipById;
using GymX.Application.Modules.PayrollBonuses.Commands.CreatePayrollBonus;
using GymX.Application.Modules.SalaryFormulas.Commands.CreateSalaryFormula;
using GymX.Application.Modules.SalaryFormulas.Commands.DeleteSalaryFormula;
using GymX.Application.Modules.SalaryFormulas.Commands.ToggleSalaryFormulaStatus;
using GymX.Application.Modules.SalaryFormulas.Commands.UpdateSalaryFormula;
using GymX.Application.Modules.SalaryFormulas.DTOs.Response;
using GymX.Application.Modules.Schedules.Commands.AssignWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.RegisterMyWorkSchedules;
using GymX.Application.Modules.Schedules.DTOs.Request;
using GymX.Application.Modules.Violations.Commands.CancelViolation;
using GymX.Application.Modules.Violations.Commands.CreateViolation;
using GymX.Application.Modules.Violations.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Identity;
using GymX.Domain.Constants.Payroll;
using GymX.Domain.Entities.Attendance;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Payroll;
using GymX.Domain.Errors;

namespace GymX.Application.Tests.Modules.Payroll;

public class PayrollCrossModuleTests
{
    // =========================================================================
    // 1. CÔNG THỨC LƯƠNG: PER_SHIFT duy nhất, bỏ ALL, siết 0-70% PT & 0-20% HH,
    //    tự ngưng bản cũ cùng vai trò, và luồng xóa bản Ngừng áp dụng
    // =========================================================================

    [Fact]
    public void SalaryFormulaValidator_ShouldRejectAllRole_Monthly_AndOutOfRangePercents()
    {
        var validator = new CreateSalaryFormulaCommandValidator();

        var badAll = validator.Validate(new CreateSalaryFormulaCommand(
            "CT All", "ALL", SalaryBaseRateType.PerShift, 200_000m, 26, 50m, 5m, new DateOnly(2026, 12, 1), null));
        Assert.False(badAll.IsValid);
        Assert.Contains(badAll.Errors, e => e.PropertyName == nameof(CreateSalaryFormulaCommand.TargetRole));

        var badMonthly = validator.Validate(new CreateSalaryFormulaCommand(
            "CT Monthly", RoleCode.Trainer, "MONTHLY", 5_000_000m, 26, 50m, 5m, new DateOnly(2026, 12, 1), null));
        Assert.False(badMonthly.IsValid);
        Assert.Contains(badMonthly.Errors, e => e.PropertyName == nameof(CreateSalaryFormulaCommand.BaseRateType));

        var badPtOver70 = validator.Validate(new CreateSalaryFormulaCommand(
            "CT PT 75", RoleCode.Trainer, SalaryBaseRateType.PerShift, 200_000m, 26, 75m, 5m, new DateOnly(2026, 12, 1), null));
        Assert.False(badPtOver70.IsValid);
        Assert.Contains(badPtOver70.Errors, e => e.PropertyName == nameof(CreateSalaryFormulaCommand.PricePerPtSession));

        var badCommOver20 = validator.Validate(new CreateSalaryFormulaCommand(
            "CT Comm 25", RoleCode.Receptionist, SalaryBaseRateType.PerShift, 250_000m, 26, 0m, 25m, new DateOnly(2026, 12, 1), null));
        Assert.False(badCommOver20.IsValid);
        Assert.Contains(badCommOver20.Errors, e => e.PropertyName == nameof(CreateSalaryFormulaCommand.SalesCommissionPercent));

        var validTrainer = validator.Validate(new CreateSalaryFormulaCommand(
            "CT HLV 2026", RoleCode.Trainer, SalaryBaseRateType.PerShift, 200_000m, 26, 50m, 10m, new DateOnly(2026, 12, 1), null));
        Assert.True(validTrainer.IsValid);

        var validRec = validator.Validate(new CreateSalaryFormulaCommand(
            "CT Lễ tân 2026", RoleCode.Receptionist, SalaryBaseRateType.PerShift, 250_000m, 26, 0m, 3m, new DateOnly(2026, 12, 1), null));
        Assert.True(validRec.IsValid);
    }

    [Fact]
    public async Task CreateSalaryFormula_ShouldAutoDeactivatePreviousActiveFormulaOfSameRole()
    {
        var adminId = Guid.NewGuid();
        string? deactivatedRole = null;
        SalaryFormula? addedFormula = null;

        var repo = Stub<ISalaryFormulaRepository>((m, args) => m.Name switch
        {
            nameof(ISalaryFormulaRepository.ExistsNameAsync) => Task.FromResult(false),
            nameof(ISalaryFormulaRepository.DeactivateOtherActiveByRoleAsync) =>
                Run(() => deactivatedRole = (string)args![0]!),
            nameof(ISalaryFormulaRepository.AddAsync) =>
                Run(() => addedFormula = (SalaryFormula)args![0]!),
            nameof(ISalaryFormulaRepository.GetFormulaDetailByIdAsync) =>
                Task.FromResult<SalaryFormulaDto?>(new SalaryFormulaDto
                {
                    Id = addedFormula!.Id,
                    Name = addedFormula.Name,
                    TargetRole = addedFormula.TargetRole,
                    BaseRateType = addedFormula.BaseRateType,
                    BaseRate = addedFormula.BaseRate,
                    StandardWorkDays = addedFormula.StandardWorkDays,
                    PricePerPtSession = addedFormula.PricePerPtSession,
                    SalesCommissionPercent = addedFormula.SalesCommissionPercent,
                    EffectiveDate = addedFormula.EffectiveDate,
                    Status = addedFormula.Status
                }),
            _ => throw new NotImplementedException(m.Name)
        });

        var currentUser = Stub<ICurrentUserService>((m, _) =>
            m.Name == "get_UserId" ? adminId.ToString() : null);
        var notification = Stub<INotificationService>((_, _) => Task.CompletedTask);
        var uow = Stub<IUnitOfWork>((_, _) => Task.FromResult(1));

        var handler = new CreateSalaryFormulaCommandHandler(repo, currentUser, notification, uow);
        var result = await handler.Handle(new CreateSalaryFormulaCommand(
            "Chính sách HLV mới", RoleCode.Trainer, SalaryBaseRateType.PerShift, 220_000m, 26, 50m, 10m,
            new DateOnly(2026, 12, 1), null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(RoleCode.Trainer, deactivatedRole);
        Assert.Equal(SalaryBaseRateType.PerShift, result.Value.BaseRateType);
        Assert.Equal(EmployeeStatus.Active, result.Value.Status);
    }

    [Fact]
    public async Task DeleteSalaryFormula_ShouldEnforceInactiveAndUnusedGuards()
    {
        var activeFormula = SalaryFormula.Create(
            "HLV Active", RoleCode.Trainer, SalaryBaseRateType.PerShift, 200_000m, 26, 50m, 10m,
            new DateOnly(2026, 12, 1), Guid.NewGuid());
        var inactiveReferenced = SalaryFormula.Create(
            "HLV Old Used", RoleCode.Trainer, SalaryBaseRateType.PerShift, 180_000m, 26, 45m, 8m,
            new DateOnly(2026, 10, 1), Guid.NewGuid());
        inactiveReferenced.Deactivate();

        var inactiveUnused = SalaryFormula.Create(
            "HLV Draft Unused", RoleCode.Trainer, SalaryBaseRateType.PerShift, 190_000m, 26, 50m, 8m,
            new DateOnly(2026, 11, 1), Guid.NewGuid());
        inactiveUnused.Deactivate();

        SalaryFormula? deletedEntity = null;
        var notification = Stub<INotificationService>((_, _) => Task.CompletedTask);
        var uow = Stub<IUnitOfWork>((_, _) => Task.FromResult(1));

        // 1) Block deleting ACTIVE formula
        var repoActive = Stub<ISalaryFormulaRepository>((m, _) => m.Name switch
        {
            nameof(ISalaryFormulaRepository.GetByIdAsync) => Task.FromResult<SalaryFormula?>(activeFormula),
            _ => throw new NotImplementedException(m.Name)
        });
        var resActive = await new DeleteSalaryFormulaCommandHandler(repoActive, notification, uow)
            .Handle(new DeleteSalaryFormulaCommand(activeFormula.Id), CancellationToken.None);
        Assert.True(resActive.IsFailure);
        Assert.Equal(SalaryFormulaErrors.CannotDeleteActive.Code, resActive.Error.Code);

        // 2) Block deleting INACTIVE formula referenced by payroll period
        var repoUsed = Stub<ISalaryFormulaRepository>((m, _) => m.Name switch
        {
            nameof(ISalaryFormulaRepository.GetByIdAsync) => Task.FromResult<SalaryFormula?>(inactiveReferenced),
            nameof(ISalaryFormulaRepository.IsReferencedByAnyPayrollPeriodAsync) => Task.FromResult(true),
            _ => throw new NotImplementedException(m.Name)
        });
        var resUsed = await new DeleteSalaryFormulaCommandHandler(repoUsed, notification, uow)
            .Handle(new DeleteSalaryFormulaCommand(inactiveReferenced.Id), CancellationToken.None);
        Assert.True(resUsed.IsFailure);
        Assert.Equal(SalaryFormulaErrors.CannotDeleteInUse.Code, resUsed.Error.Code);

        // 3) Succeed deleting unreferenced INACTIVE formula
        var repoUnused = Stub<ISalaryFormulaRepository>((m, args) => m.Name switch
        {
            nameof(ISalaryFormulaRepository.GetByIdAsync) => Task.FromResult<SalaryFormula?>(inactiveUnused),
            nameof(ISalaryFormulaRepository.IsReferencedByAnyPayrollPeriodAsync) => Task.FromResult(false),
            nameof(ISalaryFormulaRepository.Delete) => RunSync(() => deletedEntity = (SalaryFormula)args![0]!),
            _ => throw new NotImplementedException(m.Name)
        });
        var resOk = await new DeleteSalaryFormulaCommandHandler(repoUnused, notification, uow)
            .Handle(new DeleteSalaryFormulaCommand(inactiveUnused.Id), CancellationToken.None);
        Assert.True(resOk.IsSuccess);
        Assert.Same(inactiveUnused, deletedEntity);
    }

    // =========================================================================
    // 2. PHIẾU LƯƠNG & THƯỞNG KPI: Cộng đúng thưởng KPI ngay lần đầu,
    //    không lặp note, đồng bộ tiền phạt, validate thưởng tháng cũ
    // =========================================================================

    [Fact]
    public void Payslip_MathAndLiveSync_ShouldStayConsistent()
    {
        // 26 ca × 200k = 5.2tr; dạy PT = 2tr; hoa hồng = 1tr; thưởng KPI = 500k; phạt = 100k
        var slip = Payslip.Create(
            payrollPeriodId: Guid.NewGuid(),
            employeeId: Guid.NewGuid(),
            baseSalary: 5_200_000m,
            workedShifts: 26,
            lateCount: 1,
            earlyLeaveCount: 0,
            bonusAmount: 3_000_000m, // teaching + commission
            penaltyAmount: 100_000m,
            ptSessionsCount: 10,
            ptTeachingAmount: 2_000_000m,
            salesRevenue: 10_000_000m,
            commissionAmount: 1_000_000m,
            kpiBonusAmount: 500_000m,
            note: "Công thức: HLV");

        // BonusAmount phải gồm cả kpiBonusAmount ngay từ Create!
        Assert.Equal(3_500_000m, slip.BonusAmount);
        Assert.Equal(8_600_000m, slip.TotalSalary); // 5.2tr + 3.5tr - 100k

        // Điều chỉnh thưởng KPI 2 lần liên tiếp -> không lặp chuỗi "| Thưởng KPI:"
        slip.AdjustKpiBonus(800_000m, "Vượt KPI");
        slip.AdjustKpiBonus(1_000_000m, "Chốt cuối tháng");
        Assert.Equal(4_000_000m, slip.BonusAmount);
        Assert.Equal(9_100_000m, slip.TotalSalary);
        Assert.Equal(1, slip.Note!.Split("| Thưởng KPI:").Length - 1);

        // Đồng bộ phạt realtime
        slip.UpdatePenalty(300_000m);
        Assert.Equal(300_000m, slip.PenaltyAmount);
        Assert.Equal(8_900_000m, slip.TotalSalary);
    }

    [Fact]
    public void CreatePayrollBonusValidator_ShouldAllowPastMonth_AndRequirePositionWhenByPosition()
    {
        var validator = new CreatePayrollBonusCommandValidator();

        var pastMonthHolidayValid = validator.Validate(new CreatePayrollBonusCommand(
            Month: 11, Year: 2026, BonusType: PayrollBonusTypes.Holiday,
            TargetType: PayrollBonusTargetTypes.All, Position: null, EmployeeIds: null, Amount: 500_000m));
        Assert.True(pastMonthHolidayValid.IsValid);

        var pastMonthKpiValid = validator.Validate(new CreatePayrollBonusCommand(
            Month: 11, Year: 2026, BonusType: PayrollBonusTypes.Kpi,
            TargetType: PayrollBonusTargetTypes.Individual, Position: null, EmployeeIds: [Guid.NewGuid()], Amount: 500_000m));
        Assert.True(pastMonthKpiValid.IsValid);

        var missingPosition = validator.Validate(new CreatePayrollBonusCommand(
            Month: 12, Year: 2026, BonusType: PayrollBonusTypes.Holiday,
            TargetType: PayrollBonusTargetTypes.ByPosition, Position: null, EmployeeIds: null, Amount: 500_000m));
        Assert.False(missingPosition.IsValid);
        Assert.Contains(missingPosition.Errors, e => e.PropertyName == nameof(CreatePayrollBonusCommand.Position));
    }

    // =========================================================================
    // 3. VI PHẠM ↔ PHIẾU LƯƠNG: Chấp nhận quy định APPLIED và tự đồng bộ phạt
    // =========================================================================

    [Fact]
    public async Task CreateAndCancelViolation_ShouldSyncPenaltyToDraftPayslip()
    {
        var employee = Employee.Create(Guid.NewGuid(), "NVPT99", RoleCode.Trainer, 200_000m, new DateOnly(2026, 1, 1));
        var effectiveFromUtc = new DateTime(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc); // 01:00 VN ngày 11/12/2026
        var rule = PenaltyRule.Create(
            name: "Đi trễ quá 15 phút",
            fineAmount: 150_000m,
            severityLevel: "MEDIUM",
            effectiveFrom: effectiveFromUtc,
            status: PenaltyRuleStatus.Applied,
            customCode: "QD01",
            violationType: RuleTargetAudience.Trainer);
        Assert.Equal(new DateOnly(2026, 12, 11), rule.EffectiveDate); // Kiểm tra chuẩn múi giờ VN (UTC+7)

        var occurredAt = DateTime.UtcNow;
        var syncCalls = 0;
        Violation? createdViolation = null;

        var violationRepo = Stub<IViolationRepository>((m, args) => m.Name switch
        {
            nameof(IViolationRepository.IsDateInClosedPayrollPeriodAsync) => Task.FromResult(false),
            nameof(IViolationRepository.GenerateNextViolationCodeAsync) => Task.FromResult("VP-20261219-0001"),
            nameof(IViolationRepository.AddAsync) => Run(() => createdViolation = (Violation)args![0]!),
            nameof(IViolationRepository.GetViolationDetailByIdAsync) => Task.FromResult<ViolationDetailDto?>(
                new ViolationDetailDto(
                    createdViolation!.Id, createdViolation.ViolationCode, employee.Id, employee.EmployeeCode,
                    "HLV Test", employee.Position, rule.Id, rule.RuleCode, rule.Name, rule.ViolationType,
                    rule.FineAmount, occurredAt, null, null, ViolationStatus.Confirmed, null, null, null,
                    Guid.NewGuid(), "Admin", null, DateTime.UtcNow)),
            nameof(IViolationRepository.GetByIdAsync) => Task.FromResult(createdViolation),
            _ => throw new NotImplementedException(m.Name)
        });

        var ruleRepo = Stub<IPenaltyRuleRepository>((m, _) =>
            m.Name == nameof(IPenaltyRuleRepository.GetByIdAsync) ? Task.FromResult<PenaltyRule?>(rule) : throw new NotImplementedException(m.Name));
        var empRepo = Stub<IEmployeeRepository>((m, _) =>
            m.Name == nameof(IEmployeeRepository.GetByIdAsync) ? Task.FromResult<Employee?>(employee) : throw new NotImplementedException(m.Name));
        var payrollRepo = Stub<IPayrollRepository>((m, _) =>
            m.Name == nameof(IPayrollRepository.SyncEmployeeViolationPenaltyAsync)
                ? Run(() => syncCalls++)
                : throw new NotImplementedException(m.Name));
        var notification = Stub<INotificationService>((_, _) => Task.CompletedTask);
        var uow = Stub<IUnitOfWork>((_, _) => Task.FromResult(1));

        var createHandler = new CreateViolationCommandHandler(violationRepo, ruleRepo, empRepo, payrollRepo, notification, uow);
        var createRes = await createHandler.Handle(
            new CreateViolationCommand(employee.Id, rule.Id, occurredAt, Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(createRes.IsSuccess);
        Assert.Equal(1, syncCalls);

        var cancelHandler = new CancelViolationCommandHandler(violationRepo, payrollRepo, notification, uow);
        var cancelRes = await cancelHandler.Handle(
            new CancelViolationCommand(createdViolation!.Id, "Nhầm ca trực", Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(cancelRes.IsSuccess);
        Assert.Equal(2, syncCalls);
    }

    // =========================================================================
    // 4. CHỐT KỲ LƯƠNG ↔ TÀI CHÍNH (CHI LƯƠNG SALARY) & BẢO MẬT MY-PAYSLIPS
    // =========================================================================

    [Fact]
    public async Task LockPayrollPeriod_ShouldRejectDraft_AndAutoCreateSalaryExpenseOnConfirmed()
    {
        var adminId = Guid.NewGuid();
        var currentUser = Stub<ICurrentUserService>((m, _) =>
            m.Name == "get_UserId" ? adminId.ToString() : null);
        var notification = Stub<INotificationService>((_, _) => Task.CompletedTask);
        var uow = Stub<IUnitOfWork>((_, _) => Task.FromResult(1));

        // 1) Không cho chốt kỳ đang ở trạng thái DRAFT
        var draftPeriod = PayrollPeriod.Create(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), Guid.NewGuid());
        var draftPayrollRepo = Stub<IPayrollRepository>((m, _) => m.Name switch
        {
            nameof(IPayrollRepository.GetByIdAsync) => Task.FromResult<PayrollPeriod?>(draftPeriod),
            _ => throw new NotImplementedException(m.Name)
        });
        var unusedExpenseRepo = Stub<IExpenseRepository>((_, _) => throw new NotImplementedException());

        var draftLockRes = await new LockPayrollPeriodCommandHandler(draftPayrollRepo, unusedExpenseRepo, currentUser, notification, uow)
            .Handle(new LockPayrollPeriodCommand(draftPeriod.Id), CancellationToken.None);
        Assert.True(draftLockRes.IsFailure);
        Assert.Equal(PayrollErrors.PeriodNotCalculated.Code, draftLockRes.Error.Code);

        // 2) Chốt kỳ đã tính -> finalize payslips + khóa bản ghi liên quan + tự lập phiếu chi SALARY
        var calcPeriod = PayrollPeriod.Create(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), Guid.NewGuid());
        calcPeriod.MarkAsCalculated();

        var slip1 = Payslip.Create(calcPeriod.Id, Guid.NewGuid(), 5_200_000m, 26, 0, 0, 1_800_000m, 0m, 10, 1_000_000m, 8_000_000m, 800_000m, 0m);
        var slip2 = Payslip.Create(calcPeriod.Id, Guid.NewGuid(), 6_500_000m, 26, 0, 0, 300_000m, 100_000m, 0, 0m, 10_000_000m, 300_000m, 0m);
        var expectedTotalSalary = slip1.TotalSalary + slip2.TotalSalary; // 7_000_000 + 6_700_000 = 13_700_000
        var user1Id = Guid.NewGuid();
        var user2Id = Guid.NewGuid();

        var finalizedRelated = false;
        Expense? createdExpense = null;
        var notifiedUsers = new List<(Guid UserId, string Title, string Content, string Type)>();

        var staffNotification = Stub<INotificationService>((m, args) =>
        {
            if (m.Name == nameof(INotificationService.SendNotificationAsync))
            {
                notifiedUsers.Add(((Guid)args![0]!, (string)args[1]!, (string)args[2]!, (string)args[3]!));
                return Task.FromResult(new GymX.Application.Modules.Notifications.DTOs.NotificationDto());
            }

            return Task.CompletedTask;
        });

        var calcPayrollRepo = Stub<IPayrollRepository>((m, _) => m.Name switch
        {
            nameof(IPayrollRepository.GetByIdAsync) => Task.FromResult<PayrollPeriod?>(calcPeriod),
            nameof(IPayrollRepository.GetPayslipsByPeriodIdAsync) => Task.FromResult(new List<Payslip> { slip1, slip2 }),
            nameof(IPayrollRepository.FinalizePeriodRelatedRecordsAsync) => Run(() => finalizedRelated = true),
            nameof(IPayrollRepository.GetEmployeeUserIdsMapAsync) => Task.FromResult(new Dictionary<Guid, Guid>
            {
                [slip1.EmployeeId] = user1Id,
                [slip2.EmployeeId] = user2Id
            }),
            nameof(IPayrollRepository.GetPayrollPeriodDetailByIdAsync) => Task.FromResult<PayrollPeriodDetailDto?>(
                new PayrollPeriodDetailDto
                {
                    Id = calcPeriod.Id,
                    PeriodStart = calcPeriod.PeriodStart,
                    PeriodEnd = calcPeriod.PeriodEnd,
                    Status = calcPeriod.Status,
                    TotalSalary = expectedTotalSalary,
                    TotalEmployees = 2
                }),
            _ => throw new NotImplementedException(m.Name)
        });

        var expenseRepo = Stub<IExpenseRepository>((m, args) => m.Name switch
        {
            nameof(IExpenseRepository.GenerateNextExpenseCodeAsync) => Task.FromResult("PC-20261219-0001"),
            nameof(IExpenseRepository.AddAsync) => Run(() => createdExpense = (Expense)args![0]!),
            _ => throw new NotImplementedException(m.Name)
        });

        var lockRes = await new LockPayrollPeriodCommandHandler(calcPayrollRepo, expenseRepo, currentUser, staffNotification, uow)
            .Handle(new LockPayrollPeriodCommand(calcPeriod.Id), CancellationToken.None);

        Assert.True(lockRes.IsSuccess);
        Assert.Equal(PayrollPeriodStatus.Confirmed, calcPeriod.Status);
        Assert.Equal(PayslipStatus.Finalized, slip1.Status);
        Assert.Equal(PayslipStatus.Finalized, slip2.Status);
        Assert.True(finalizedRelated);
        Assert.NotNull(createdExpense);
        Assert.Equal(ExpenseCategory.Salary, createdExpense!.Category);
        Assert.Equal(expectedTotalSalary, createdExpense.Amount);
        Assert.Equal(2, notifiedUsers.Count);
        Assert.Contains(notifiedUsers, n => n.UserId == user1Id && n.Type == NotificationType.Payroll && n.Title.Contains("12/2026"));
        Assert.Contains(notifiedUsers, n => n.UserId == user2Id && n.Type == NotificationType.Payroll && n.Title.Contains("12/2026"));
    }

    [Fact]
    public async Task UnlockPayrollPeriod_ShouldRejectNonConfirmed_AndReopenConfirmedPeriodWithPayslips()
    {
        var adminUserId = Guid.NewGuid();
        var currentUser = Stub<ICurrentUserService>((m, _) => m.Name == "get_UserId" ? adminUserId.ToString() : null);
        var uow = Stub<IUnitOfWork>((m, _) => m.Name == nameof(IUnitOfWork.SaveChangesAsync) ? Task.FromResult(1) : Task.CompletedTask);
        var notification = Stub<INotificationService>((_, _) => Task.CompletedTask);

        // 1) Kỳ lương chưa khóa -> không thể mở khóa
        var calculatedPeriod = PayrollPeriod.Create(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), Guid.NewGuid());
        calculatedPeriod.MarkAsCalculated();

        var notConfirmedRepo = Stub<IPayrollRepository>((m, _) => m.Name switch
        {
            nameof(IPayrollRepository.GetByIdAsync) => Task.FromResult<PayrollPeriod?>(calculatedPeriod),
            _ => throw new NotImplementedException(m.Name)
        });

        var failRes = await new UnlockPayrollPeriodCommandHandler(notConfirmedRepo, currentUser, notification, uow)
            .Handle(new UnlockPayrollPeriodCommand(calculatedPeriod.Id), CancellationToken.None);

        Assert.True(failRes.IsFailure);
        Assert.Equal(PayrollErrors.PeriodNotConfirmed.Code, failRes.Error.Code);

        // 2) Kỳ lương đã khóa -> mở lại Calculated + payslips chuyển Adjusting (vẫn hiện bên NV với badge Đang điều chỉnh) + gọi ReopenPeriodRelatedRecordsAsync + thông báo NV
        var confirmedPeriod = PayrollPeriod.Create(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), Guid.NewGuid());
        confirmedPeriod.MarkAsCalculated();
        confirmedPeriod.Confirm(adminUserId);

        var slip = Payslip.Create(confirmedPeriod.Id, Guid.NewGuid(), 5_200_000m, 26, 0, 0, 0m, 0m);
        slip.FinalizePayslip();
        var staffUserId = Guid.NewGuid();

        var reopenedRelated = false;
        var batchNotifiedUserIds = new List<Guid>();
        var unlockNotification = Stub<INotificationService>((m, args) =>
        {
            if (m.Name == nameof(INotificationService.SendBatchNotificationsAsync))
            {
                batchNotifiedUserIds.AddRange((IEnumerable<Guid>)args![0]!);
                return Task.FromResult<IReadOnlyList<GymX.Application.Modules.Notifications.DTOs.NotificationDto>>([]);
            }

            return Task.CompletedTask;
        });

        var confirmedRepo = Stub<IPayrollRepository>((m, _) => m.Name switch
        {
            nameof(IPayrollRepository.GetByIdAsync) => Task.FromResult<PayrollPeriod?>(confirmedPeriod),
            nameof(IPayrollRepository.GetPayslipsByPeriodIdAsync) => Task.FromResult(new List<Payslip> { slip }),
            nameof(IPayrollRepository.ReopenPeriodRelatedRecordsAsync) => Run(() => reopenedRelated = true),
            nameof(IPayrollRepository.GetEmployeeUserIdsMapAsync) => Task.FromResult(new Dictionary<Guid, Guid>
            {
                [slip.EmployeeId] = staffUserId
            }),
            nameof(IPayrollRepository.GetPayrollPeriodDetailByIdAsync) => Task.FromResult<PayrollPeriodDetailDto?>(
                new PayrollPeriodDetailDto
                {
                    Id = confirmedPeriod.Id,
                    PeriodStart = confirmedPeriod.PeriodStart,
                    PeriodEnd = confirmedPeriod.PeriodEnd,
                    Status = confirmedPeriod.Status,
                    TotalSalary = slip.TotalSalary,
                    TotalEmployees = 1
                }),
            _ => throw new NotImplementedException(m.Name)
        });

        var unlockRes = await new UnlockPayrollPeriodCommandHandler(confirmedRepo, currentUser, unlockNotification, uow)
            .Handle(new UnlockPayrollPeriodCommand(confirmedPeriod.Id), CancellationToken.None);

        Assert.True(unlockRes.IsSuccess);
        Assert.Equal(PayrollPeriodStatus.Calculated, confirmedPeriod.Status);
        Assert.Null(confirmedPeriod.ConfirmedBy);
        Assert.Null(confirmedPeriod.ConfirmedAt);
        Assert.Equal(PayslipStatus.Adjusting, slip.Status);
        Assert.True(reopenedRelated);
        Assert.Contains(staffUserId, batchNotifiedUserIds);
    }

    [Fact]
    public async Task GetMyPayslipById_ShouldHideDraftPayslip_AndAllowFinalizedPayslip()
    {
        var userId = Guid.NewGuid();
        var employee = Employee.Create(userId, "NVLT01", RoleCode.Receptionist, 250_000m, new DateOnly(2026, 1, 1));
        var draftId = Guid.NewGuid();
        var finalId = Guid.NewGuid();
        var adjustingId = Guid.NewGuid();

        var currentUser = Stub<ICurrentUserService>((m, _) => m.Name == "get_UserId" ? userId.ToString() : null);
        var empRepo = Stub<IEmployeeRepository>((m, _) =>
            m.Name == nameof(IEmployeeRepository.GetByUserIdAsync) ? Task.FromResult<Employee?>(employee) : throw new NotImplementedException(m.Name));
        var payrollRepo = Stub<IPayrollRepository>((m, args) =>
        {
            if (m.Name != nameof(IPayrollRepository.GetPayslipDetailByIdAsync))
                throw new NotImplementedException(m.Name);

            var id = (Guid)args![0]!;
            return Task.FromResult<PayslipDetailDto?>(new PayslipDetailDto
            {
                Id = id,
                EmployeeId = employee.Id,
                Status = id == finalId
                    ? PayslipStatus.Finalized
                    : id == adjustingId
                        ? PayslipStatus.Adjusting
                        : PayslipStatus.Draft,
                TotalSalary = 6_500_000m
            });
        });

        var handler = new GetMyPayslipByIdQueryHandler(currentUser, empRepo, payrollRepo);

        var draftRes = await handler.Handle(new GetMyPayslipByIdQuery(draftId), CancellationToken.None);
        Assert.True(draftRes.IsFailure);
        Assert.Equal("Payroll.PayslipNotFound", draftRes.Error.Code);

        var finalRes = await handler.Handle(new GetMyPayslipByIdQuery(finalId), CancellationToken.None);
        Assert.True(finalRes.IsSuccess);
        Assert.Equal(finalId, finalRes.Value.Id);

        var adjustingRes = await handler.Handle(new GetMyPayslipByIdQuery(adjustingId), CancellationToken.None);
        Assert.True(adjustingRes.IsSuccess);
        Assert.Equal(adjustingId, adjustingRes.Value.Id);
    }

    [Fact]
    public async Task GetMonthlyAttendanceSummary_ShouldValidateMonthYear_AndReturnLiveSummary()
    {
        var expected = new MonthlyAttendanceSummaryDto
        {
            Month = 1,
            Year = 2027,
            IsLive = true,
            TotalEmployees = 1,
            TotalSalary = 250_000m,
            Items =
            [
                new PayslipSummaryDto
                {
                    EmployeeCode = "NVLT01",
                    EmployeeName = "Lễ Tân",
                    WorkedShifts = 1,
                    BaseSalary = 250_000m,
                    TotalSalary = 250_000m,
                    Status = PayslipStatus.Live
                }
            ]
        };

        var payrollRepo = Stub<IPayrollRepository>((m, _) =>
            m.Name == nameof(IPayrollRepository.GetMonthlyAttendanceSummaryAsync)
                ? Task.FromResult(expected)
                : throw new NotImplementedException(m.Name));

        var handler = new GetMonthlyAttendanceSummaryQueryHandler(payrollRepo);

        var invalidMonthRes = await handler.Handle(new GetMonthlyAttendanceSummaryQuery(13, 2027), CancellationToken.None);
        Assert.True(invalidMonthRes.IsFailure);
        Assert.Equal(PayrollErrors.InvalidMonth.Code, invalidMonthRes.Error.Code);

        var validRes = await handler.Handle(new GetMonthlyAttendanceSummaryQuery(1, 2027), CancellationToken.None);
        Assert.True(validRes.IsSuccess);
        Assert.True(validRes.Value.IsLive);
        Assert.Single(validRes.Value.Items);
        Assert.Equal(1, validRes.Value.Items.First().WorkedShifts);
    }

    // =========================================================================
    // 5. ĐĂNG KÝ CA LÀM VIỆC: Nhân viên tối đa 1 ca/ngày; Admin vẫn bổ sung thêm ca được
    // =========================================================================

    [Fact]
    public async Task RegisterMyWorkSchedules_ShouldLimitOneShiftPerDay_WhileAdminCanAssignExtraShift()
    {
        var userId = Guid.NewGuid();
        var employee = Employee.Create(userId, "NVLT02", RoleCode.Receptionist, 250_000m, new DateOnly(2026, 1, 1));
        var morningShift = ShiftDefinition.Create("Ca sáng", new TimeOnly(6, 0), new TimeOnly(14, 0), maxEmployees: 4);
        var afternoonShift = ShiftDefinition.Create("Ca chiều", new TimeOnly(14, 0), new TimeOnly(22, 0), maxEmployees: 6);
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(1);

        var storedSchedules = new List<EmployeeWorkSchedule>();

        var scheduleRepo = Stub<IWorkScheduleRepository>((m, args) => m.Name switch
        {
            nameof(IWorkScheduleRepository.GetExistingEntryAsync) =>
                Task.FromResult(storedSchedules.FirstOrDefault(s =>
                    s.EmployeeId == (Guid)args![0]! &&
                    s.ShiftId == (Guid)args![1]! &&
                    s.WorkDate == (DateOnly)args![2]!)),
            nameof(IWorkScheduleRepository.HasActiveScheduleOnDateAsync) =>
                Task.FromResult(storedSchedules.Any(s =>
                    s.EmployeeId == (Guid)args![0]! &&
                    s.WorkDate == (DateOnly)args![1]! &&
                    s.Status != ScheduleStatus.Cancelled &&
                    s.Status != ScheduleStatus.Rejected)),
            nameof(IWorkScheduleRepository.CountApprovedByShiftAndDateAsync) =>
                Task.FromResult(storedSchedules.Count(s =>
                    s.ShiftId == (Guid)args![0]! &&
                    s.WorkDate == (DateOnly)args![1]! &&
                    s.Status == ScheduleStatus.Approved)),
            nameof(IWorkScheduleRepository.AddAsync) =>
                Run(() => storedSchedules.Add((EmployeeWorkSchedule)args![0]!)),
            _ => throw new NotImplementedException(m.Name)
        });

        var shiftRepo = Stub<IGenericRepository<ShiftDefinition>>((m, args) =>
            m.Name == nameof(IGenericRepository<ShiftDefinition>.GetByIdAsync)
                ? Task.FromResult<ShiftDefinition?>((Guid)args![0]! == morningShift.Id ? morningShift : afternoonShift)
                : throw new NotImplementedException(m.Name));

        var empRepo = Stub<IEmployeeRepository>((m, _) => m.Name switch
        {
            nameof(IEmployeeRepository.GetByUserIdAsync) => Task.FromResult<Employee?>(employee),
            nameof(IEmployeeRepository.GetByIdAsync) => Task.FromResult<Employee?>(employee),
            _ => throw new NotImplementedException(m.Name)
        });

        var currentUser = Stub<ICurrentUserService>((m, _) => m.Name == "get_UserId" ? userId.ToString() : null);
        var notification = Stub<INotificationService>((_, _) => Task.CompletedTask);
        var uow = Stub<IUnitOfWork>((_, _) => Task.FromResult(1));

        // 1) Nhân viên gửi 2 ca trong cùng 1 ngày -> chỉ đăng ký được 1 ca, ca thứ 2 bị skip
        var registerHandler = new RegisterMyWorkSchedulesCommandHandler(
            currentUser, empRepo, scheduleRepo, shiftRepo, notification, uow);

        var regResult = await registerHandler.Handle(
            new RegisterMyWorkSchedulesCommand([
                new RegisterMyScheduleItemRequest(morningShift.Id, targetDate, null),
                new RegisterMyScheduleItemRequest(afternoonShift.Id, targetDate, null)
            ]),
            CancellationToken.None);

        Assert.True(regResult.IsSuccess);
        Assert.Equal(1, regResult.Value.RegisteredCount);
        Assert.Single(regResult.Value.SkippedReasons);
        Assert.Single(storedSchedules);

        // 2) Nhân viên thử đăng ký thêm Ca chiều ở lần gọi tiếp theo -> bị chặn (đã có ca trong ngày)
        var regSecondTry = await registerHandler.Handle(
            new RegisterMyWorkSchedulesCommand([
                new RegisterMyScheduleItemRequest(afternoonShift.Id, targetDate, null)
            ]),
            CancellationToken.None);

        Assert.True(regSecondTry.IsFailure);
        Assert.Equal("Schedule.RegisterFailed", regSecondTry.Error.Code);

        // 3) Admin phân công bổ sung Ca chiều cùng ngày -> vẫn thành công bình thường!
        var assignHandler = new AssignWorkScheduleCommandHandler(
            scheduleRepo, empRepo, shiftRepo, notification, uow);

        var assignRes = await assignHandler.Handle(
            new AssignWorkScheduleCommand(employee.Id, afternoonShift.Id, targetDate, Guid.NewGuid(), "Trực thay đồng nghiệp"),
            CancellationToken.None);

        Assert.True(assignRes.IsSuccess);
        Assert.Equal(2, storedSchedules.Count);
    }

    // =========================================================================
    // Helper Stub Proxy
    // =========================================================================

    private static Task Run(Action action)
    {
        action();
        return Task.CompletedTask;
    }

    private static object? RunSync(Action action)
    {
        action();
        return null;
    }

    private static T Stub<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, SimpleStubProxy>();
        ((SimpleStubProxy)(object)proxy).Handler = handler;
        return proxy;
    }

    public class SimpleStubProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?> Handler { get; set; } = (_, _) => null;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => Handler(targetMethod!, args);
    }
}
