using GymX.Application.Modules.Employees.Commands.AttendanceCheck;
using GymX.Application.Modules.Employees.Commands.ChangeEmployeeStatus;
using GymX.Application.Modules.Employees.Commands.CreateEmployee;
using GymX.Application.Modules.Employees.Commands.DeleteEmployee;
using GymX.Application.Modules.Employees.Commands.UpdateEmployee;
using GymX.Application.Modules.Employees.Commands.UpdateMyEmployeeProfile;
using GymX.Application.Modules.Employees.DTOs.Request;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Application.Modules.Employees.Queries.GetAllEmployeeCheckins;
using GymX.Application.Modules.Employees.Queries.GetEmployeeById;
using GymX.Application.Modules.Employees.Queries.GetEmployeeCheckinById;
using GymX.Application.Modules.Employees.Queries.GetEmployeeCheckins;
using GymX.Application.Modules.Employees.Queries.GetEmployeeLookup;
using GymX.Application.Modules.Employees.Queries.GetEmployees;
using GymX.Application.Modules.Employees.Queries.GetMyEmployeeProfile;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.EmployeesController;

[ApiController]
[Route("api/v1/admin/employees")]
[Authorize]
public class EmployeesController(ISender sender) : ControllerBase
{
    [HttpGet("/api/v1/employees/me")]
    public async Task<IActionResult> GetMyEmployeeProfile(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyEmployeeProfileQuery(), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> ChangeEmployeeStatus(
        [FromRoute] Guid id,
        [FromBody] ChangeEmployeeStatusBody request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ChangeEmployeeStatusCommand(id, request.Status), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Cập nhật trạng thái nhân viên thành công." });
        }

        return result.Error.Code switch
        {
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    public record ChangeEmployeeStatusBody(string Status);

    [HttpPatch("/api/v1/employees/me")]
    public async Task<IActionResult> UpdateMyEmployeeProfile([FromBody] UpdateMyEmployeeProfileRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(UpdateMyEmployeeProfileCommand.FromRequest(request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Cập nhật hồ sơ nhân viên thành công." });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            "Employee.NationalIdExists" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpGet("/api/v1/employees/lookup")]
    [Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
    public async Task<IActionResult> GetEmployeeLookup(
        [FromQuery] string? positions,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetEmployeeLookupQuery(positions), cancellationToken);
        return Ok(new { success = true, data = result.Value });
    }

    [HttpGet]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> GetEmployees(
        [FromQuery] string? search,
        [FromQuery] string? position,
        [FromQuery] string? status,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool? hasFaceEnrolled = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetEmployeesQuery(search, position, status, pageIndex, pageSize, hasFaceEnrolled),
            cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> GetEmployeeById([FromRoute] Guid id, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetEmployeeByIdQuery(id), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpGet("checkins")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> GetAllEmployeeCheckins(
        [FromQuery] string? search,
        [FromQuery] Guid? employeeId,
        [FromQuery] string? position,
        [FromQuery] string? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetAllEmployeeCheckinsQuery(search, employeeId, position, status, fromDate, toDate, pageIndex, pageSize),
            cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
    }

    [HttpGet("checkins/{attendanceId:guid}")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> GetEmployeeCheckinById(
        [FromRoute] Guid attendanceId,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetEmployeeCheckinByIdQuery(attendanceId), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Attendance.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpGet("{id:guid}/checkins")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> GetEmployeeCheckins(
        [FromRoute] Guid id,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetEmployeeCheckinsQuery(id, pageIndex, pageSize, fromDate, toDate, status),
            cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPost("attendance/face-scan")]
    [Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> FaceScanAttendance(
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = new { code = "Attendance.InvalidImage", description = "Vui lòng chụp ảnh khuôn mặt để chấm công." } });
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp"))
        {
            return BadRequest(new { error = new { code = "Attendance.InvalidImageFormat", description = "Định dạng ảnh không hợp lệ." } });
        }

        if (file.Length > 5 * 1024 * 1024)
        {
            return BadRequest(new { error = new { code = "Attendance.FileTooLarge", description = "Dung lượng ảnh vượt quá 5MB." } });
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, cancellationToken);
        var result = await sender.Send(new FaceCheckAttendanceCommand(ms.ToArray()), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = result.Value.Message });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            "Attendance.NoEnrolledEmployees" or "Attendance.FaceNotMatched" => NotFound(new { error = result.Error }),
            "Attendance.AlreadyCompletedToday" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    public record ManualCheckAttendanceRequest(string? Note = null);
    public record ManualCheckOutRecordRequest(DateTime? CheckOutAt = null, string? Note = null);

    [HttpPost("checkins/{attendanceId:guid}/manual-checkout")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> ManualCheckOutRecord(
        [FromRoute] Guid attendanceId,
        [FromBody] ManualCheckOutRecordRequest? request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new ManualCheckOutRecordCommand(attendanceId, request?.CheckOutAt, request?.Note),
            cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = result.Value.Message });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            "Attendance.NotFound" => NotFound(new { error = result.Error }),
            "Attendance.AlreadyCheckedOut" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPost("{id:guid}/attendance/manual-check")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> ManualCheckAttendance(
        [FromRoute] Guid id,
        [FromBody] ManualCheckAttendanceRequest? request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ManualCheckAttendanceCommand(id, request?.Note), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = result.Value.Message });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            "Attendance.AlreadyCompletedToday" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPost]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> CreateEmployee([FromBody] CreateEmployeeRequest request, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(CreateEmployeeCommand.FromRequest(request), cancellationToken);

        if (result.IsSuccess)
        {
            return CreatedAtAction(
                nameof(GetEmployeeById),
                new { id = result.Value.Id },
                new { success = true, data = result.Value, message = "Thêm nhân viên thành công." });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            "User.EmailExists" => Conflict(new { error = result.Error }),
            "User.PhoneExists" => Conflict(new { error = result.Error }),
            "Employee.NationalIdExists" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> UpdateEmployee([FromRoute] Guid id, [FromBody] UpdateEmployeeRequest request, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(UpdateEmployeeCommand.FromRequest(id, request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Cập nhật thông tin nhân viên thành công." });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            "User.NotFound" => NotFound(new { error = result.Error }),
            "User.EmailExists" => Conflict(new { error = result.Error }),
            "User.PhoneExists" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> DeleteEmployee([FromRoute] Guid id, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new DeleteEmployeeCommand(id), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, message = "Xóa nhân viên thành công." });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }
}
