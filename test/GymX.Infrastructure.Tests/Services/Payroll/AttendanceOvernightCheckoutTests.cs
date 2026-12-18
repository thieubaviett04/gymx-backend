using System.Reflection;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Identity;
using GymX.Domain.Entities.Attendance;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Identity;
using GymX.Infrastructure.Services;

namespace GymX.Infrastructure.Tests.Services.Payroll;

public class AttendanceOvernightCheckoutTests
{
    [Fact]
    public async Task ProcessCheckAsync_ShouldCheckOutOpenOvernightShiftFromYesterday()
    {
        var nowUtc = DateTime.UtcNow;
        var todayVn = DateOnly.FromDateTime(nowUtc.AddHours(7));
        var yesterdayVn = todayVn.AddDays(-1);

        var user = User.CreateWithPassword("pt.night@gymx.vn", "HLV Ca Đêm", "hash");
        var employee = Employee.Create(user.Id, "NVPT88", RoleCode.Trainer, 200_000m, todayVn.AddMonths(-1));
        // Ca qua đêm: 22:00 hôm qua -> 06:00 hôm nay (EndTime <= StartTime)
        var nightShift = ShiftDefinition.Create("Ca đêm", new TimeOnly(22, 0), new TimeOnly(6, 0), maxEmployees: 2);
        var yesterdaySchedule = EmployeeWorkSchedule.CreateApproved(employee.Id, nightShift.Id, yesterdayVn, Guid.NewGuid());
        var openRecord = EmployeeAttendanceRecord.Create(yesterdaySchedule.Id, AttendanceStatus.MissingCheckOut);
        openRecord.RecordCheckIn(nowUtc.AddHours(-6), "FACE", yesterdayVn, nightShift.StartTime);

        var updated = false;
        var empRepo = Stub<IEmployeeRepository>((m, args) => m.Name switch
        {
            nameof(IEmployeeRepository.GetApprovedSchedulesWithAttendanceAsync) =>
                Task.FromResult(
                    (DateOnly)args![1]! == yesterdayVn
                        ? new List<(EmployeeWorkSchedule Schedule, ShiftDefinition Shift, EmployeeAttendanceRecord? Record)>
                          { (yesterdaySchedule, nightShift, openRecord) }
                        : new List<(EmployeeWorkSchedule Schedule, ShiftDefinition Shift, EmployeeAttendanceRecord? Record)>()),
            nameof(IEmployeeRepository.UpdateAttendanceRecord) => RunSync(() => updated = true),
            nameof(IEmployeeRepository.GetEmployeeCheckinByIdAsync) =>
                Task.FromResult<EmployeeCheckinItemDto?>(new EmployeeCheckinItemDto
                {
                    Id = openRecord.Id,
                    EmployeeId = employee.Id,
                    EmployeeCode = employee.EmployeeCode,
                    EmployeeName = user.FullName,
                    WorkDate = yesterdayVn,
                    ShiftName = nightShift.Name,
                    CheckInAt = openRecord.CheckInAt,
                    CheckOutAt = openRecord.CheckOutAt,
                    Status = openRecord.Status
                }),
            _ => throw new NotImplementedException(m.Name)
        });

        var notification = Stub<INotificationService>((_, _) => Task.CompletedTask);
        var uow = Stub<IUnitOfWork>((_, _) => Task.FromResult(1));
        var service = new AttendanceCheckService(empRepo, notification, uow);

        var result = await service.ProcessCheckAsync(employee, user, "FACE", 0.98, null, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("CHECK_OUT", result.Value.ActionType);
        Assert.True(updated);
        Assert.NotNull(openRecord.CheckOutAt);
    }

    private static object? RunSync(Action action)
    {
        action();
        return null;
    }

    private static T Stub<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, InfraStubProxy>();
        ((InfraStubProxy)(object)proxy).Handler = handler;
        return proxy;
    }

    public class InfraStubProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?> Handler { get; set; } = (_, _) => null;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => Handler(targetMethod!, args);
    }
}
