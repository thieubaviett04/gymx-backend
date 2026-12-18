using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Packages;
using GymX.Domain.Constants.Payroll;
using GymX.Domain.Entities.Attendance;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;
using GymX.Domain.Entities.Payroll;
using GymX.Domain.Entities.Training;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Persistence.Seeders;

public static class FinanceSeeder
{
    public static async Task SeedAsync(ApplicationDbContext context)
    {
        var deskRole = await context.Roles.FirstOrDefaultAsync(r => r.Code == RoleCode.Receptionist);
        var deskUser = await context.Users.FirstOrDefaultAsync(u => u.Email == "quay@gymx.vn");
        if (deskUser is null && deskRole is not null)
        {
            var deskPasswordHash = BCrypt.Net.BCrypt.HashPassword("GymX@123456", workFactor: 12);
            deskUser = User.CreateWithPassword("quay@gymx.vn", "Quầy Lễ Tân GymX", deskPasswordHash);
            deskUser.VerifyEmail();
            deskUser.AssignRole(deskRole.Id);
            await context.Users.AddAsync(deskUser);
            await context.SaveChangesAsync();
        }

        var adminUser = await context.Users.FirstOrDefaultAsync(u => u.Email == "admin@gymx.vn");
        var adminId = adminUser?.Id ?? Guid.NewGuid();

        var nowVn = DateTime.UtcNow.AddHours(7);
        var todayVn = DateOnly.FromDateTime(nowVn);

        var trainerRole = await context.Roles.FirstOrDefaultAsync(r => r.Code == RoleCode.Trainer);
        var trainerUser = await context.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == "pt@gymx.vn");
        if (trainerUser is null && trainerRole is not null)
        {
            var trainerPasswordHash = BCrypt.Net.BCrypt.HashPassword("GymX@123456", workFactor: 12);
            trainerUser = User.CreateWithPassword("pt@gymx.vn", "HLV GymX Demo", trainerPasswordHash);
            trainerUser.UpdateProfile("0987654329", "MALE", new DateOnly(1994, 5, 15), "Hà Nội, Việt Nam");
            trainerUser.VerifyEmail();
            trainerUser.AssignRole(trainerRole.Id);
            await context.Users.AddAsync(trainerUser);
            await context.SaveChangesAsync();
        }
        else if (trainerUser is not null && trainerUser.IsDeleted)
        {
            trainerUser = null;
        }

        if (trainerUser is not null && !await context.Employees.IgnoreQueryFilters().AnyAsync(e => e.UserId == trainerUser.Id))
        {
            var trainerEmp = Employee.Create(
                trainerUser.Id,
                "NVPT01",
                RoleCode.Trainer,
                5000000m,
                todayVn.AddMonths(-2),
                "036094009999");
            await context.Employees.AddAsync(trainerEmp);
            await context.SaveChangesAsync();
        }

        var trainerId = trainerUser?.Id ?? adminId;

        var recUser = await context.Users.FirstOrDefaultAsync(u => u.Email == "receptionist@gymx.vn");
        var recId = recUser?.Id ?? adminId;

        if (!await context.SalaryFormulas.AnyAsync())
        {
            var trainerFormula = SalaryFormula.Create(
                "Chính sách lương Huấn luyện viên 2026",
                "TRAINER",
                SalaryBaseRateType.PerShift,
                200000m,
                26,
                50m,
                10.0m,
                todayVn.AddMonths(-2),
                adminId,
                "Áp dụng cho toàn bộ HLV cá nhân (PT) làm việc chính thức tại cơ sở");

            var receptionistFormula = SalaryFormula.Create(
                "Chính sách lương Lễ tân 2026",
                "RECEPTIONIST",
                SalaryBaseRateType.PerShift,
                250000m,
                26,
                0m,
                3.0m,
                todayVn.AddMonths(-2),
                adminId,
                "Áp dụng cho nhân viên lễ tân trực sảnh và tư vấn dịch vụ");

            await context.SalaryFormulas.AddRangeAsync(trainerFormula, receptionistFormula);
            await context.SaveChangesAsync();
        }
        else
        {
            var allFormulas = await context.SalaryFormulas.ToListAsync();
            var updatedFormulas = false;

            foreach (var f in allFormulas)
            {
                var targetPtShare = f.PricePerPtSession > 100m ? 50m : f.PricePerPtSession;
                var targetBaseRate = f.BaseRate;
                if (f.BaseRateType != SalaryBaseRateType.PerShift || f.BaseRate > 1_000_000m)
                {
                    var stdShifts = f.StandardWorkDays > 0 ? f.StandardWorkDays : 26;
                    targetBaseRate = f.TargetRole == "TRAINER"
                        ? 200000m
                        : f.TargetRole == "RECEPTIONIST"
                            ? 250000m
                            : Math.Round((f.BaseRate / stdShifts) / 1000m, MidpointRounding.AwayFromZero) * 1000m;
                }

                if (f.BaseRateType != SalaryBaseRateType.PerShift ||
                    f.BaseRate != targetBaseRate ||
                    f.PricePerPtSession != targetPtShare)
                {
                    f.Update(
                        f.Name,
                        f.TargetRole,
                        SalaryBaseRateType.PerShift,
                        targetBaseRate,
                        f.StandardWorkDays > 0 ? f.StandardWorkDays : 26,
                        f.TargetRole == "RECEPTIONIST" ? 0m : targetPtShare,
                        f.SalesCommissionPercent,
                        f.EffectiveDate,
                        f.Description);
                    updatedFormulas = true;
                }
                if (f.TargetRole == "ALL" && f.Status == EmployeeStatus.Active)
                {
                    f.Deactivate();
                    updatedFormulas = true;
                }
            }

            // Đảm bảo mỗi đối tượng (TRAINER, RECEPTIONIST) chỉ có tối đa 1 công thức đang áp dụng
            foreach (var roleGroup in allFormulas
                .Where(f => f.Status == EmployeeStatus.Active && f.TargetRole != "ALL")
                .GroupBy(f => f.TargetRole))
            {
                var extras = roleGroup
                    .OrderByDescending(f => f.EffectiveDate)
                    .ThenByDescending(f => f.CreatedDate)
                    .Skip(1)
                    .ToList();

                foreach (var extra in extras)
                {
                    extra.Deactivate();
                    updatedFormulas = true;
                }
            }

            if (updatedFormulas)
            {
                await context.SaveChangesAsync();
            }
        }

        if (!await context.ShiftDefinitions.AnyAsync())
        {
            var morningShift = ShiftDefinition.Create("Ca sáng", new TimeOnly(6, 0), new TimeOnly(14, 0), maxEmployees: 4);
            var afternoonShift = ShiftDefinition.Create("Ca chiều", new TimeOnly(14, 0), new TimeOnly(22, 0), maxEmployees: 6);
            await context.ShiftDefinitions.AddRangeAsync(morningShift, afternoonShift);
            await context.SaveChangesAsync();
        }

        var shifts = await context.ShiftDefinitions.ToListAsync();
        var morning = shifts.FirstOrDefault(s => s.Name == "Ca sáng") ?? shifts.First();
        var afternoon = shifts.FirstOrDefault(s => s.Name == "Ca chiều") ?? shifts.First();

        var updatedShiftCapacity = false;
        if (morning.MaxEmployees != 4)
        {
            morning.UpdateMaxEmployees(4);
            updatedShiftCapacity = true;
        }
        if (afternoon.MaxEmployees != 6)
        {
            afternoon.UpdateMaxEmployees(6);
            updatedShiftCapacity = true;
        }
        foreach (var sh in shifts)
        {
            if (sh.Id != morning.Id && sh.Id != afternoon.Id && sh.MaxEmployees <= 0)
            {
                sh.UpdateMaxEmployees(4);
                updatedShiftCapacity = true;
            }
        }
        if (updatedShiftCapacity)
        {
            await context.SaveChangesAsync();
        }

        var inactiveEmployees = await context.Employees
            .Where(e => !e.IsDeleted && (e.EmployeeCode == "NV0018" || e.EmployeeCode == "NV0020"))
            .ToListAsync();

        foreach (var emp in inactiveEmployees)
        {
            emp.UpdateInfo(emp.Position, emp.BaseSalaryRate, EmployeeStatus.Active);
        }
        if (inactiveEmployees.Count > 0)
        {
            await context.SaveChangesAsync();
        }

        var employees = await context.Employees
            .Where(e => !e.IsDeleted && e.EmploymentStatus == EmployeeStatus.Active)
            .OrderBy(e => e.EmployeeCode)
            .Take(10)
            .ToListAsync();

        if (trainerUser is not null)
        {
            var trainerEmployee = await context.Employees
                .FirstOrDefaultAsync(e => !e.IsDeleted && e.UserId == trainerUser.Id);
            if (trainerEmployee is not null && employees.All(e => e.Id != trainerEmployee.Id))
            {
                employees.Add(trainerEmployee);
            }
        }

        var monthStart = new DateOnly(todayVn.Year, todayVn.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var startUtc = monthStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);

        var spec = await context.Specializations.FirstOrDefaultAsync();
        var specId = spec?.Id ?? Guid.NewGuid();

        var profiles = new Dictionary<string, (int attendedDays, int[] lateDays, int ptSessions, decimal salesRevenue, bool hasViolation)>
        {
            ["NV0018"] = (26, [], 35, 30000000m, false),
            ["NV0020"] = (25, [], 0, 14000000m, false),
            ["NV0021"] = (24, [4, 12], 0, 15000000m, true),
            ["NV0022"] = (26, [], 32, 25000000m, false),
            ["NV0023"] = (25, [7], 0, 10000000m, false),
            ["NV0024"] = (24, [5], 25, 18000000m, false),
            ["NV0025"] = (26, [], 28, 20000000m, false),
            ["NV0026"] = (22, [], 0, 8000000m, false),
            ["NV0027"] = (26, [], 0, 12000000m, false),
            ["NV0028"] = (20, [8], 0, 6000000m, false)
        };

        var empIds = employees.Select(e => e.Id).ToList();
        var existingSchedulesCount = await context.EmployeeWorkSchedules
            .CountAsync(s => empIds.Contains(s.EmployeeId) && s.WorkDate >= monthStart && s.WorkDate <= monthEnd);

        var morningOverloaded = await context.EmployeeWorkSchedules
            .Where(s => s.ShiftId == morning.Id &&
                        s.WorkDate >= monthStart &&
                        s.WorkDate <= monthEnd &&
                        (s.Status == ScheduleStatus.Approved || s.Status == ScheduleStatus.Completed))
            .GroupBy(s => s.WorkDate)
            .AnyAsync(g => g.Count() > 2);

        var morningRecId = employees
            .FirstOrDefault(e => !string.Equals(e.Position, "TRAINER", StringComparison.OrdinalIgnoreCase))?.Id;
        var morningPtId = employees
            .FirstOrDefault(e => string.Equals(e.Position, "TRAINER", StringComparison.OrdinalIgnoreCase))?.Id;

        var demoReceptionistsPre = employees
            .Where(e => !string.Equals(e.Position, "TRAINER", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var demoSamplesPre = demoReceptionistsPre.Count >= 3 ? demoReceptionistsPre : employees;
        var sampleApprovedEmpId = demoSamplesPre.Count >= 3 ? demoSamplesPre[1].Id : (Guid?)null;
        var sampleCancelledEmpId = demoSamplesPre.Count >= 3 ? demoSamplesPre[2].Id : (Guid?)null;
        var sampleApprovedDate = todayVn.AddDays(2);
        var sampleCancelledDate = todayVn.AddDays(3);

        if (existingSchedulesCount < employees.Count * 24 || morningOverloaded)
        {
            var oldSchedules = await context.EmployeeWorkSchedules
                .Where(s => empIds.Contains(s.EmployeeId) && s.WorkDate >= monthStart && s.WorkDate <= monthEnd)
                .ToListAsync();

            if (oldSchedules.Count > 0)
            {
                var oldScheduleIds = oldSchedules.Select(s => s.Id).ToList();
                var oldRecords = await context.EmployeeAttendanceRecords
                    .Where(a => oldScheduleIds.Contains(a.WorkScheduleId))
                    .ToListAsync();
                context.EmployeeAttendanceRecords.RemoveRange(oldRecords);
                context.EmployeeWorkSchedules.RemoveRange(oldSchedules);
                await context.SaveChangesAsync();
            }

            var allSchedules = new List<EmployeeWorkSchedule>();
            var allRecords = new List<EmployeeAttendanceRecord>();

            for (var empIdx = 0; empIdx < employees.Count; empIdx++)
            {
                var emp = employees[empIdx];
                profiles.TryGetValue(emp.EmployeeCode, out var profile);
                if (profile.attendedDays == 0)
                {
                    profile = (26, [], emp.Position == "TRAINER" ? 20 : 0, 10000000m, false);
                }

                // Ca sáng tối đa 2 nhân viên (1 Lễ tân + 1 PT trực sàn), các nhân sự còn lại trực Ca chiều
                var isMorningCrew = emp.Id == morningRecId || emp.Id == morningPtId;
                var shift = isMorningCrew ? morning : afternoon;
                var offDayOfWeek = (DayOfWeek)(empIdx % 7);

                var empSchedules = new List<EmployeeWorkSchedule>();
                for (var d = 1; d <= monthEnd.Day && empSchedules.Count < 26; d++)
                {
                    var workDate = new DateOnly(todayVn.Year, todayVn.Month, d);
                    if (workDate.DayOfWeek == offDayOfWeek) continue;
                    if (!isMorningCrew && emp.Id == sampleCancelledEmpId && workDate == sampleCancelledDate) continue;

                    var schedule = EmployeeWorkSchedule.Create(emp.Id, shift.Id, workDate);
                    schedule.Approve(adminId);
                    empSchedules.Add(schedule);
                }
                allSchedules.AddRange(empSchedules);
            }

            await context.EmployeeWorkSchedules.AddRangeAsync(allSchedules);
            await context.SaveChangesAsync();

            foreach (var emp in employees)
            {
                profiles.TryGetValue(emp.EmployeeCode, out var profile);
                if (profile.attendedDays == 0) profile.attendedDays = 26;

                var isMorningCrew = emp.Id == morningRecId || emp.Id == morningPtId;
                var shiftStart = isMorningCrew ? new TimeOnly(6, 0) : new TimeOnly(14, 0);
                var shiftEnd = isMorningCrew ? new TimeOnly(14, 0) : new TimeOnly(22, 0);

                var empSchedules = allSchedules.Where(s => s.EmployeeId == emp.Id).OrderBy(s => s.WorkDate).ToList();
                var attendCount = Math.Min(profile.attendedDays, empSchedules.Count);

                for (var i = 0; i < attendCount; i++)
                {
                    var sch = empSchedules[i];
                    if (sch.WorkDate == sampleApprovedDate && emp.Id == sampleApprovedEmpId) continue;
                    var isLate = profile.lateDays != null && profile.lateDays.Contains(i + 1);
                    var checkInTime = sch.WorkDate.ToDateTime(isLate ? shiftStart.AddMinutes(15) : shiftStart.AddMinutes(-5), DateTimeKind.Utc).AddHours(-7);
                    var checkOutTime = sch.WorkDate.ToDateTime(shiftEnd.AddMinutes(5), DateTimeKind.Utc).AddHours(-7);

                    var att = EmployeeAttendanceRecord.Create(sch.Id, AttendanceStatus.Present);
                    att.MarkCheckIn(checkInTime, AttendanceMethod.FaceRecognition, isLate ? 15 : 0);
                    att.MarkCheckOut(checkOutTime, AttendanceMethod.FaceRecognition, 0);
                    allRecords.Add(att);
                }
            }

            await context.EmployeeAttendanceRecords.AddRangeAsync(allRecords);
            await context.SaveChangesAsync();
        }

        // Seed 3 ca mẫu (Chờ duyệt, Đã duyệt chưa chấm công, Đã hủy) trên tuần kế tiếp để test thao tác duyệt/hủy
        var demoReceptionists = employees
            .Where(e => !string.Equals(e.Position, "TRAINER", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var demoEmployeesForSamples = demoReceptionists.Count >= 3
            ? demoReceptionists
            : employees;

        if (demoEmployeesForSamples.Count >= 3)
        {
            var datePending = todayVn.AddDays(1);
            var dateApproved = todayVn.AddDays(2);
            var dateCancelled = todayVn.AddDays(3);

            var hasPendingDemo = await context.EmployeeWorkSchedules
                .AnyAsync(s => s.Status == ScheduleStatus.Registered && s.WorkDate >= todayVn);
            if (!hasPendingDemo)
            {
                var empPending = demoEmployeesForSamples[0];
                var existsSlot = await context.EmployeeWorkSchedules
                    .FirstOrDefaultAsync(s => s.EmployeeId == empPending.Id && s.ShiftId == afternoon.Id && s.WorkDate == datePending);
                if (existsSlot is null)
                {
                    await context.EmployeeWorkSchedules.AddAsync(
                        EmployeeWorkSchedule.Create(empPending.Id, afternoon.Id, datePending, "Đăng ký ca trực chiều bổ sung"));
                }
            }

            var hasApprovedFutureDemo = await context.EmployeeWorkSchedules
                .AnyAsync(s => s.Status == ScheduleStatus.Approved &&
                               s.WorkDate >= todayVn &&
                               !context.EmployeeAttendanceRecords.Any(a => a.WorkScheduleId == s.Id));
            if (!hasApprovedFutureDemo)
            {
                var empApproved = demoEmployeesForSamples[1];
                var existsSlot = await context.EmployeeWorkSchedules
                    .FirstOrDefaultAsync(s => s.EmployeeId == empApproved.Id && s.ShiftId == afternoon.Id && s.WorkDate == dateApproved);
                if (existsSlot is null)
                {
                    await context.EmployeeWorkSchedules.AddAsync(
                        EmployeeWorkSchedule.CreateApproved(empApproved.Id, afternoon.Id, dateApproved, adminId, "Ca đã duyệt trực quầy"));
                }
            }

            var hasCancelledDemo = await context.EmployeeWorkSchedules
                .AnyAsync(s => s.Status == ScheduleStatus.Cancelled);
            if (!hasCancelledDemo)
            {
                var empCancelled = demoEmployeesForSamples[2];
                var existsSlot = await context.EmployeeWorkSchedules
                    .FirstOrDefaultAsync(s => s.EmployeeId == empCancelled.Id && s.ShiftId == afternoon.Id && s.WorkDate == dateCancelled);
                if (existsSlot is null)
                {
                    var cancelledSchedule = EmployeeWorkSchedule.Create(
                        empCancelled.Id, afternoon.Id, dateCancelled, "Xin hủy ca do bận việc cá nhân");
                    cancelledSchedule.Cancel();
                    await context.EmployeeWorkSchedules.AddAsync(cancelledSchedule);
                }
            }

            await context.SaveChangesAsync();
        }

        // Đảm bảo luôn có ít nhất 1 bản ghi đã check-in nhưng chưa check-out trong ngày hôm nay để test chấm công tay
        var hasMissingCheckoutToday = await (
            from a in context.EmployeeAttendanceRecords
            join s in context.EmployeeWorkSchedules on a.WorkScheduleId equals s.Id
            where s.WorkDate == todayVn && a.CheckInAt != null && a.CheckOutAt == null
            select a.Id
        ).AnyAsync();

        if (!hasMissingCheckoutToday && employees.Count > 0)
        {
            var openCandidate = await (
                from s in context.EmployeeWorkSchedules
                where s.WorkDate == todayVn
                    && s.Status == ScheduleStatus.Approved
                    && !context.EmployeeAttendanceRecords.Any(a => a.WorkScheduleId == s.Id)
                select s
            ).FirstOrDefaultAsync();

            if (openCandidate is null)
            {
                foreach (var emp in employees)
                {
                    var hasAfternoonToday = await context.EmployeeWorkSchedules
                        .AnyAsync(s => s.EmployeeId == emp.Id && s.ShiftId == afternoon.Id && s.WorkDate == todayVn);
                    if (!hasAfternoonToday)
                    {
                        openCandidate = EmployeeWorkSchedule.CreateApproved(
                            emp.Id,
                            afternoon.Id,
                            todayVn,
                            adminId,
                            "Ca trực đang làm việc (chưa check-out)");
                        await context.EmployeeWorkSchedules.AddAsync(openCandidate);
                        await context.SaveChangesAsync();
                        break;
                    }
                }
            }

            if (openCandidate is not null)
            {
                var targetShift = openCandidate.ShiftId == morning.Id ? morning : afternoon;
                var sampleCheckInUtc = todayVn
                    .ToDateTime(targetShift.StartTime.AddMinutes(-5), DateTimeKind.Utc)
                    .AddHours(-7);

                var missingCheckoutRecord = EmployeeAttendanceRecord.Create(
                    openCandidate.Id,
                    AttendanceStatus.MissingCheckOut,
                    "Nhân viên đã vào ca nhưng chưa ghi nhận check-out");
                missingCheckoutRecord.MarkCheckIn(sampleCheckInUtc, AttendanceMethod.FaceRecognition, 0);

                await context.EmployeeAttendanceRecords.AddAsync(missingCheckoutRecord);
                await context.SaveChangesAsync();
            }
        }

        foreach (var emp in employees.Where(e => e.Position == "TRAINER"))
        {
            var trainerEntity = await context.Trainers.FirstOrDefaultAsync(t => t.EmployeeId == emp.Id);
            if (trainerEntity == null)
            {
                trainerEntity = Trainer.Create(emp.Id, specId, 3, 1.2m, "HLV chuyên nghiệp GymX");
                await context.Trainers.AddAsync(trainerEntity);
                await context.SaveChangesAsync();
            }

            profiles.TryGetValue(emp.EmployeeCode, out var profile);
            var targetSessions = profile.ptSessions > 0 ? profile.ptSessions : 25;

            var existingCount = await context.TrainingSessions
                .CountAsync(s => s.TrainerId == trainerEntity.Id && s.StartAt >= startUtc);

            if (existingCount < targetSessions)
            {
                var needed = targetSessions - existingCount;
                var sessionsToAdd = new List<TrainingSession>();
                for (var s = 1; s <= needed; s++)
                {
                    var day = ((existingCount + s) % 26) + 1;
                    var sessionDate = new DateOnly(todayVn.Year, todayVn.Month, day);
                    var sessionStart = sessionDate.ToDateTime(new TimeOnly(15, 0), DateTimeKind.Utc).AddHours(-7);
                    var sessionEnd = sessionDate.ToDateTime(new TimeOnly(16, 0), DateTimeKind.Utc).AddHours(-7);

                    var session = TrainingSession.Create(Guid.NewGuid(), trainerEntity.Id, Guid.NewGuid(), sessionStart, sessionEnd, 200000m);
                    session.Complete(trainerEntity.Id);
                    sessionsToAdd.Add(session);
                }
                await context.TrainingSessions.AddRangeAsync(sessionsToAdd);
                await context.SaveChangesAsync();
            }

            if (trainerUser != null && emp.UserId == trainerUser.Id)
            {
                var hasAssignedPtContract = await context.MemberPackages
                    .AnyAsync(mp => mp.TrainerId == trainerEntity.Id && mp.Status == MemberPackageStatus.Active);

                if (!hasAssignedPtContract)
                {
                    var activeMembers = await context.Members
                        .Where(m => !m.IsDeleted && m.MemberStatus == MemberStatus.Active)
                        .OrderBy(m => m.MemberCode)
                        .Take(2)
                        .ToListAsync();

                    var ptPackage = await context.Packages
                        .Where(p => !p.IsDeleted && p.Status == PackageStatus.Active && p.TotalSessions > 0)
                        .OrderByDescending(p => p.TotalSessions)
                        .FirstOrDefaultAsync();

                    if (activeMembers.Count > 0 && ptPackage != null)
                    {
                        var totalSessions = ptPackage.TotalSessions ?? 12;
                        var seededContracts = new List<MemberPackage>();
                        var seededPtSessions = new List<TrainingSession>();

                        for (var idx = 0; idx < activeMembers.Count; idx++)
                        {
                            var memberItem = activeMembers[idx];
                            var startDate = todayVn.AddDays(-12);
                            var endDate = todayVn.AddDays(idx == 0 ? 45 : 6);
                            var contractNo = $"HD-PT-{todayVn:yyyyMMdd}-{91 + idx:D2}";
                            var memberPkg = MemberPackage.Create(
                                memberItem.Id,
                                ptPackage.Id,
                                ptPackage.Price,
                                startDate,
                                endDate,
                                totalSessions,
                                adminId,
                                totalSessions: totalSessions,
                                trainerId: trainerEntity.Id);
                            memberPkg.SetContractMetadata(
                                contractNo,
                                startDate,
                                0m,
                                0m,
                                0,
                                0,
                                emp.UserId,
                                startDate,
                                null,
                                idx == 0 ? "Tập tăng cơ và cải thiện thể lực" : "Học viên ưu tiên nhắc lịch tập");
                            memberPkg.Activate();

                            var usedSeedCount = idx == 0 ? Math.Min(3, Math.Max(1, totalSessions - 4)) : Math.Max(0, totalSessions - 2);
                            for (var doneIdx = 0; doneIdx < usedSeedCount; doneIdx++)
                            {
                                memberPkg.CompletePtSession();
                                var sessionDate = todayVn.AddDays(-(usedSeedCount - doneIdx));
                                if (sessionDate < startDate)
                                {
                                    sessionDate = startDate;
                                }
                                seededPtSessions.Add(TrainingSession.CreateCompletedPtSession(
                                    memberItem.Id,
                                    trainerEntity.Id,
                                    memberPkg.Id,
                                    trainerEntity.Id,
                                    sessionDate,
                                    trainerEntity.PricePerSession,
                                    $"Buổi tập PT số {doneIdx + 1}"));
                            }

                            seededContracts.Add(memberPkg);
                        }

                        await context.MemberPackages.AddRangeAsync(seededContracts);
                        if (seededPtSessions.Count > 0)
                        {
                            await context.TrainingSessions.AddRangeAsync(seededPtSessions);
                        }
                        await context.SaveChangesAsync();
                    }
                }
            }
        }

        var badInvoices = await context.Invoices
            .Where(i => i.CustomerName != null && (i.CustomerName.Contains("Gói tập") || i.CustomerName.Contains("Buổi tập")))
            .ToListAsync();
        if (badInvoices.Count > 0)
        {
            var badIds = badInvoices.Select(i => i.Id).ToList();
            var oldPayments = await context.Payments.Where(p => badIds.Contains(p.InvoiceId)).ToListAsync();
            context.Payments.RemoveRange(oldPayments);
            context.Invoices.RemoveRange(badInvoices);
            await context.SaveChangesAsync();
        }

        var firstMember = await context.Members.FirstOrDefaultAsync();
        var customerPool = new (string name, string phone, Guid? memberId)[]
        {
            ("Nguyễn Thị Thân", "0912345678", firstMember?.Id),
            ("Nguyễn Hoàng Nam", "0912345001", null),
            ("Trần Thị Mai", "0912345002", null),
            ("Lê Quốc Bảo", "0912345003", null),
            ("Đặng Thùy Trang", "0912345004", null),
            ("Phạm Minh Đức", "0912345005", null),
            ("Vũ Hải Yến", "0912345006", null),
            ("Hoàng Gia Huy", "0912345007", null),
            ("Bùi Phương Linh", "0912345008", null),
            ("Đỗ Tuấn Kiệt", "0912345009", null),
            ("Ngô Bảo Ngọc", "0912345010", null)
        };

        var existingInvoices = await context.Invoices.ToListAsync();
        foreach (var existingInvoice in existingInvoices)
        {
            if (!InvoiceReferenceType.IsValid(existingInvoice.ReferenceType))
            {
                var normalizedType = string.Equals(existingInvoice.ReferenceType, "PT_PACKAGE", StringComparison.OrdinalIgnoreCase)
                    ? InvoiceReferenceType.PtSession
                    : InvoiceReferenceType.General;
                context.Entry(existingInvoice).Property(invoice => invoice.ReferenceType).CurrentValue = normalizedType;
            }
        }
        await context.SaveChangesAsync();

        var existingPayments = await context.Payments.ToListAsync();
        foreach (var existingPayment in existingPayments)
        {
            if (!PaymentMethodType.IsValid(existingPayment.Method))
            {
                var normalizedMethod = string.Equals(existingPayment.Method?.Trim(), "Tiền mặt", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(existingPayment.Method?.Trim(), PaymentMethodType.Cash, StringComparison.OrdinalIgnoreCase)
                    ? PaymentMethodType.Cash
                    : PaymentMethodType.VietQr;
                context.Entry(existingPayment).Property(payment => payment.Method).CurrentValue = normalizedMethod;
            }
        }
        await context.SaveChangesAsync();

        var existingInvNumbers = existingInvoices.Select(invoice => invoice.InvoiceNumber).ToHashSet();
        var invoiceSeq = Math.Max(8000, existingInvoices.Count + 10000);
        foreach (var emp in employees)
        {
            profiles.TryGetValue(emp.EmployeeCode, out var profile);
            var targetRevenue = profile.salesRevenue > 0 ? profile.salesRevenue : 10000000m;

            var existingRevenue = await context.Invoices
                .Where(i => i.CreatorId == emp.UserId && i.Status == InvoiceStatus.Paid && i.IssuedAt >= startUtc)
                .SumAsync(i => i.TotalAmount);

            if (existingRevenue < targetRevenue)
            {
                var neededRevenue = targetRevenue - existingRevenue;
                var invoiceCount = Math.Max(2, (int)(neededRevenue / 4000000m));
                var perInvoice = Math.Round(neededRevenue / invoiceCount, 0);

                var empInvoices = new List<Invoice>();
                var empPayments = new List<Payment>();

                for (var k = 0; k < invoiceCount; k++)
                {
                    var day = ((k * 3 + invoiceSeq) % 25) + 1;
                    var invDate = new DateOnly(todayVn.Year, todayVn.Month, day);
                    var issuedAt = invDate.ToDateTime(new TimeOnly(10, 30), DateTimeKind.Utc).AddHours(-7);
                    var invNumber = $"INV-{invDate:yyyyMMdd}-{invoiceSeq++:D4}";
                    while (existingInvNumbers.Contains(invNumber))
                    {
                        invNumber = $"INV-{invDate:yyyyMMdd}-{invoiceSeq++:D4}";
                    }
                    existingInvNumbers.Add(invNumber);

                    string refType;
                    if (emp.Position == "TRAINER")
                    {
                        refType = (k % 4 == 0) ? InvoiceReferenceType.Package : InvoiceReferenceType.PtSession;
                    }
                    else
                    {
                        refType = (k % 4) switch
                        {
                            0 => InvoiceReferenceType.Package,
                            1 => InvoiceReferenceType.DayTicket,
                            2 => InvoiceReferenceType.PtSession,
                            _ => InvoiceReferenceType.General
                        };
                    }

                    var cust = customerPool[(k + invoiceSeq) % customerPool.Length];
                    var invoice = Invoice.CreatePaid(
                        invNumber,
                        refType,
                        Guid.NewGuid(),
                        perInvoice,
                        perInvoice,
                        issuedAt,
                        cust.memberId,
                        cust.name,
                        cust.phone,
                        emp.UserId);

                    empInvoices.Add(invoice);

                    var paymentMethod = (k % 2 == 0)
                        ? PaymentMethodType.Cash
                        : PaymentMethodType.VietQr;

                    empPayments.Add(Payment.CreateSuccess(
                        invoice.Id,
                        paymentMethod,
                        perInvoice,
                        issuedAt,
                        $"PAY-{invNumber}",
                        emp.UserId));
                }

                await context.Invoices.AddRangeAsync(empInvoices);
                await context.Payments.AddRangeAsync(empPayments);
                await context.SaveChangesAsync();
            }
        }

        var existingRules = await context.PenaltyRules.ToListAsync();
        foreach (var rule in existingRules)
        {
            if (rule.Name == "Trang phục và tác phong làm việc" && rule.ViolationType == "STAFF")
            {
                rule.UpdateInfo(rule.Name, rule.FineAmount, rule.SeverityLevel, rule.EffectiveFrom, rule.Status, rule.Description, RuleTargetAudience.General);
            }
        }

        var ruleTemplates = new (string name, decimal fine, string severity, string targetAudience, string desc)[]
        {
            ("Đi muộn hoặc về sớm quá 15 phút", 50000m, "MEDIUM", RuleTargetAudience.General, "Áp dụng cho toàn thể nhân viên khi chấm công trễ"),
            ("Nghỉ làm không phép / không báo trước", 200000m, "HIGH", RuleTargetAudience.General, "Tự ý bỏ ca trực không có sự đồng ý của quản lý"),
            ("HLV vắng mặt hoặc trễ giờ ca dạy kèm PT", 100000m, "MEDIUM", RuleTargetAudience.Trainer, "Huấn luyện viên không có mặt đúng giờ hẹn với hội viên"),
            ("HLV không cập nhật giáo án tập luyện của hội viên", 150000m, "MEDIUM", RuleTargetAudience.Trainer, "Không theo dõi và ghi chép lộ trình tập luyện"),
            ("Sử dụng điện thoại làm việc riêng trong giờ hướng dẫn", 50000m, "LOW", RuleTargetAudience.Trainer, "HLV lơ là không hỗ trợ hội viên đang tập luyện"),
            ("Rời quầy lễ tân không có người trực thay", 100000m, "MEDIUM", RuleTargetAudience.Staff, "Bỏ vị trí trực sảnh đón tiếp hội viên"),
            ("Không kiểm soát hội viên check-in vào phòng tập", 50000m, "MEDIUM", RuleTargetAudience.Staff, "Để khách vào tập khi chưa thực hiện quét mã check-in")
        };

        foreach (var t in ruleTemplates)
        {
            if (!existingRules.Any(r => r.Name == t.name))
            {
                var newRule = PenaltyRule.Create(
                    t.name,
                    t.fine,
                    t.severity,
                    todayVn.AddMonths(-3).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                    t.desc,
                    PenaltyRuleStatus.Active,
                    null,
                    null,
                    t.targetAudience);
                await context.PenaltyRules.AddAsync(newRule);
            }
        }
        await context.SaveChangesAsync();

        foreach (var emp in employees)
        {
            profiles.TryGetValue(emp.EmployeeCode, out var profile);
            if (profile.hasViolation)
            {
                var vioCode = $"VIO-{todayVn:yyyyMMdd}-{emp.EmployeeCode}";
                var existingViolation = await context.Violations
                    .AnyAsync(v => v.ViolationCode == vioCode || (v.EmployeeId == emp.Id && v.OccurredAt >= startUtc));

                if (!existingViolation)
                {
                    var penaltyRule = await context.PenaltyRules.FirstOrDefaultAsync(r => r.Status == PenaltyRuleStatus.Active)
                        ?? await context.PenaltyRules.FirstOrDefaultAsync();

                    if (penaltyRule != null)
                    {
                        var violation = Violation.Create(
                            $"VIO-{todayVn:yyyyMMdd}-{emp.EmployeeCode}",
                            emp.Id,
                            penaltyRule.Id,
                            100000m,
                            todayVn.AddDays(-3).ToDateTime(new TimeOnly(6, 15), DateTimeKind.Utc).AddHours(-7),
                            adminId,
                            null,
                            null,
                            "Đi trễ ca sáng 15 phút không có lý do chính đáng");
                        await context.Violations.AddAsync(violation);
                        await context.SaveChangesAsync();
                    }
                }
            }
        }

        var existingExpenses = await context.Expenses.ToListAsync();
        foreach (var exp in existingExpenses)
        {
            if (!ExpenseCategory.IsValid(exp.Category))
            {
                context.Entry(exp).Property(e => e.Category).CurrentValue = ExpenseCategory.Other;
            }
        }
        await context.SaveChangesAsync();

        var existingCategories = await context.Expenses.Select(e => e.Category).Distinct().ToListAsync();
        var expensesToAdd = new List<Expense>();
        var expPrefix = $"EXP-{todayVn:yyyyMM}-";
        var existingCodes = await context.Expenses.Select(e => e.ExpenseCode).ToListAsync();
        var existingCodeSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        var expSeq = 1;

        string GetNextExpenseCode()
        {
            while (true)
            {
                var code = $"{expPrefix}{expSeq:D4}";
                expSeq++;
                if (!existingCodeSet.Contains(code))
                {
                    existingCodeSet.Add(code);
                    return code;
                }
            }
        }

        var sampleDefinitions = new (string category, decimal amount, int daysAgo, string description)[]
        {
            (ExpenseCategory.Rent, 15000000m, 5, "Chi phí thuê mặt bằng phòng gym kỳ này"),
            (ExpenseCategory.Utilities, 2500000m, 3, "Thanh toán tiền điện, nước và internet tháng này"),
            (ExpenseCategory.Maintenance, 1200000m, 2, "Bảo dưỡng định kỳ dàn máy chạy bộ phòng tạ"),
            (ExpenseCategory.Equipment, 5000000m, 1, "Mua sắm bổ sung tạ tay và phụ kiện tập luyện"),
            (ExpenseCategory.Other, 800000m, 1, "Mua khăn tập, nước uống và vật tư vệ sinh")
        };

        foreach (var def in sampleDefinitions)
        {
            if (!existingCategories.Contains(def.category))
            {
                expensesToAdd.Add(Expense.Create(
                    GetNextExpenseCode(),
                    def.category,
                    def.amount,
                    todayVn.AddDays(-def.daysAgo),
                    def.description,
                    adminId));
                existingCategories.Add(def.category);
            }
        }

        if (expensesToAdd.Count > 0)
        {
            await context.Expenses.AddRangeAsync(expensesToAdd);
            await context.SaveChangesAsync();
        }

        if (!await context.KpiTemplates.AnyAsync())
        {
            var kpiTemplates = new List<KpiTemplate>
            {
                KpiTemplate.Create(
                    "HLV PT Chuyên Nghiệp",
                    RoleCode.Trainer,
                    25000000m,
                    2500000m,
                    30,
                    null,
                    "Áp dụng cho HLV cấp cao có từ 1 năm kinh nghiệm",
                    KpiTemplateStatus.Active),
                KpiTemplate.Create(
                    "HLV PT Cơ Bản",
                    RoleCode.Trainer,
                    15000000m,
                    1500000m,
                    20,
                    null,
                    "Áp dụng cho HLV mới hoặc thực tập sinh sàn tập",
                    KpiTemplateStatus.Active),
                KpiTemplate.Create(
                    "Lễ Tân Quầy Xuất Sắc",
                    RoleCode.Receptionist,
                    15000000m,
                    1500000m,
                    null,
                    15,
                    "Áp dụng cho nhân viên quầy đón tiếp và mở thẻ hội viên",
                    KpiTemplateStatus.Active)
            };

            await context.KpiTemplates.AddRangeAsync(kpiTemplates);
            await context.SaveChangesAsync();
        }

        var desyncedKpis = await context.EmployeeKpis
            .Include(k => k.KpiTemplate)
            .Where(k => k.KpiTemplate != null)
            .ToListAsync();

        var hasChanges = false;
        foreach (var kpi in desyncedKpis)
        {
            if (kpi.TargetRevenue != kpi.KpiTemplate.TargetRevenue ||
                kpi.TargetBonusAmount != kpi.KpiTemplate.TargetBonusAmount ||
                kpi.TargetPtSessions != kpi.KpiTemplate.TargetPtSessions ||
                kpi.TargetNewMembers != kpi.KpiTemplate.TargetNewMembers)
            {
                kpi.UpdateTargets(
                    kpi.KpiTemplate.TargetRevenue,
                    kpi.KpiTemplate.TargetBonusAmount,
                    kpi.KpiTemplate.TargetPtSessions,
                    kpi.KpiTemplate.TargetNewMembers,
                    kpi.Note);
                hasChanges = true;
            }
        }

        if (hasChanges)
        {
            await context.SaveChangesAsync();
        }

        if (trainerUser is not null)
        {
            var demoTrainerEmp = await context.Employees
                .AsNoTracking()
                .FirstOrDefaultAsync(employee => !employee.IsDeleted && employee.UserId == trainerUser.Id);

            if (demoTrainerEmp is not null)
            {
                var demoTrainer = await context.Trainers
                    .FirstOrDefaultAsync(trainer => trainer.EmployeeId == demoTrainerEmp.Id);

                if (demoTrainer is null)
                {
                    var defaultSpec = await context.Specializations.FirstOrDefaultAsync();
                    if (defaultSpec is not null)
                    {
                        demoTrainer = Trainer.Create(demoTrainerEmp.Id, defaultSpec.Id, 5, 350000m, "HLV cá nhân chuyên môn thể hình & dinh dưỡng.");
                        await context.Trainers.AddAsync(demoTrainer);
                        await context.SaveChangesAsync();
                    }
                }

                if (demoTrainer is not null && !await context.TrainerDocuments.AnyAsync(document => document.TrainerId == demoTrainer.Id && !document.IsDeleted))
                {
                    var verifiedCertOne = TrainerDocument.Create(
                        demoTrainer.Id,
                        TrainerDocumentTypes.PtCertificate,
                        "NASM Certified Personal Trainer (NASM-CPT)",
                        "/uploads/trainer-documents/sample-nasm-cpt.png",
                        "National Academy of Sports Medicine",
                        "NASM-CPT-2025-8841",
                        todayVn.AddYears(-1),
                        todayVn.AddYears(2));
                    verifiedCertOne.Verify(adminId);

                    var verifiedCertTwo = TrainerDocument.Create(
                        demoTrainer.Id,
                        TrainerDocumentTypes.Nutrition,
                        "Chứng chỉ Dinh dưỡng Thể thao Quốc tế (ISSN-SNS)",
                        "/uploads/trainer-documents/sample-issn-sns.png",
                        "International Society of Sports Nutrition",
                        "ISSN-SNS-2025-4412",
                        todayVn.AddMonths(-8),
                        null);
                    verifiedCertTwo.Verify(adminId);

                    var pendingCertThree = TrainerDocument.Create(
                        demoTrainer.Id,
                        TrainerDocumentTypes.FirstAid,
                        "Chứng chỉ Sơ cấp cứu & Hồi sức Tim phổi (CPR/AED)",
                        "/uploads/trainer-documents/sample-nasm-cpt.png",
                        "Hội Chữ Thập Đỏ Việt Nam",
                        "RCVN-CPR-2026-109",
                        todayVn.AddMonths(-1),
                        todayVn.AddYears(2));

                    await context.TrainerDocuments.AddRangeAsync(verifiedCertOne, verifiedCertTwo, pendingCertThree);
                    await context.SaveChangesAsync();
                }
            }
        }

        if (!await context.Promotions.IgnoreQueryFilters().AnyAsync())
        {
            await context.Promotions.AddRangeAsync(
                Promotion.Create("Ưu đãi khách hàng thân thiết", PromotionDiscountType.Percent, 10m),
                Promotion.Create("Khuyến mãi mùa hè", PromotionDiscountType.Percent, 15m),
                Promotion.Create("Voucher chào mừng hội viên mới", PromotionDiscountType.Fixed, 200000m),
                Promotion.Create("Ưu đãi thanh toán sớm", PromotionDiscountType.Fixed, 300000m));
            await context.SaveChangesAsync();
        }
    }
}
