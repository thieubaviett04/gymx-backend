using GymX.Application.Modules.Members.Commands.ActivateMemberPackage;
using GymX.Application.Modules.Members.Commands.CancelMemberPackage;
using GymX.Application.Modules.Members.Commands.ChangeMemberStatus;
using GymX.Application.Modules.Members.Commands.CreateMember;
using GymX.Application.Modules.Members.Commands.DeleteMember;
using GymX.Application.Modules.Members.Commands.RegisterMemberPackage;
using GymX.Application.Modules.Members.Commands.ReinstateMemberPackage;
using GymX.Application.Modules.Members.Commands.RenewMemberPackage;
using GymX.Application.Modules.Members.Commands.SuspendMemberPackage;
using GymX.Application.Modules.Members.Commands.TransferMemberPackage;
using GymX.Application.Modules.Members.Commands.UpdateMember;
using GymX.Application.Modules.Members.Commands.UpdateMemberPackage;
using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.Queries.GetAdminMemberPackageDetail;
using GymX.Application.Modules.Members.Queries.GetAdminMemberPackages;
using GymX.Application.Modules.Members.Queries.GetMemberCheckins;
using GymX.Application.Modules.Members.Queries.GetMemberDetail;
using GymX.Application.Modules.Members.Queries.GetMemberPackages;
using GymX.Application.Modules.Members.Queries.GetMembersPaged;
using GymX.Application.Modules.Members.Queries.GetMemberTransactions;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.MembersController;

[ApiController]
[Route("api/v1/admin/members")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class AdminMembersController(ISender sender) : ControllerBase
{
    [HttpGet("/api/v1/admin/member-packages")]
    public async Task<IActionResult> GetAllMemberPackages(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int? expiringInDays,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetAdminMemberPackagesQuery(search, status, expiringInDays, page, pageSize),
            cancellationToken);

        return result.IsSuccess
            ? Ok(new { success = true, data = result.Value })
            : BadRequest(new { error = result.Error });
    }

    [HttpGet("/api/v1/admin/member-packages/{id:guid}")]
    public async Task<IActionResult> GetMemberPackageDetail(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetAdminMemberPackageDetailQuery(id), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "MemberPackage.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpGet]
    public async Task<IActionResult> GetMembers(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int? page,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? customerSource = null,
        [FromQuery] string? attendanceLevel = null,
        [FromQuery] string? debtStatus = null,
        CancellationToken cancellationToken = default)
    {
        var effectivePage = page ?? pageIndex;
        var result = await sender.Send(
            new GetMembersPagedQuery(search, status, effectivePage, pageSize, customerSource, attendanceLevel, debtStatus),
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
    public async Task<IActionResult> GetMemberById([FromRoute] Guid id, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetMemberDetailQuery(id), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Member.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> ChangeMemberStatus(
        [FromRoute] Guid id,
        [FromBody] ChangeStatusBody request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ChangeMemberStatusCommand(id, request.Status), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Cập nhật trạng thái hội viên thành công." });
        }
        return result.Error.Code switch
        {
            "Member.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    public record ChangeStatusBody(string Status);

    [HttpPost]
    public async Task<IActionResult> CreateMember(
        [FromBody] CreateMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(CreateMemberCommand.FromRequest(request), cancellationToken);

        if (result.IsSuccess)
        {
            return CreatedAtAction(
                nameof(GetMemberById),
                new { id = result.Value.Id },
                new { success = true, data = result.Value, message = "Thêm hội viên thành công." });
        }

        return result.Error.Code switch
        {
            "User.EmailExists" => Conflict(new { error = result.Error }),
            "User.PhoneExists" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> UpdateMember(
        [FromRoute] Guid id,
        [FromBody] UpdateMemberProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(UpdateMemberCommand.FromRequest(id, request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Cập nhật hồ sơ hội viên thành công." });
        }

        return result.Error.Code switch
        {
            "Member.NotFound" => NotFound(new { error = result.Error }),
            "User.PhoneExists" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteMember(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new DeleteMemberCommand(id), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, message = "Xóa hội viên thành công." });
        }

        return result.Error.Code switch
        {
            "Member.NotFound" => NotFound(new { error = result.Error }),
            "Member.HasActivePackage" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpGet("{id:guid}/packages")]
    public async Task<IActionResult> GetMemberPackages(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetMemberPackagesQuery(id), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
    }

    [HttpPost("{id:guid}/packages/register")]
    public async Task<IActionResult> RegisterPackage(
        [FromRoute] Guid id,
        [FromBody] RegisterMemberPackageRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(RegisterMemberPackageCommand.FromRequest(id, request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Đăng ký gói tập thành công." });
        }

        return result.Error.Code switch
        {
            "Member.NotFound" => NotFound(new { error = result.Error }),
            "Package.NotFound" => NotFound(new { error = result.Error }),
            "MemberPackage.InvalidStartDate" => BadRequest(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPost("{id:guid}/packages/renew")]
    public async Task<IActionResult> RenewPackage(
        [FromRoute] Guid id,
        [FromBody] RenewPackageRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(RenewMemberPackageCommand.FromRequest(id, request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Gia hạn gói tập thành công." });
        }

        return result.Error.Code switch
        {
            "Member.NotFound" => NotFound(new { error = result.Error }),
            "MemberPackage.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("{id:guid}/packages/{packageId:guid}/suspend")]
    public async Task<IActionResult> SuspendPackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] FreezePackageRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(SuspendMemberPackageCommand.FromRequest(id, packageId, request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Bảo lưu gói tập thành công." });
        }

        return result.Error.Code switch
        {
            "MemberPackage.NotFound" => NotFound(new { error = result.Error }),
            "MemberPackage.NotActive" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("{id:guid}/packages/{packageId:guid}/reinstate")]
    public async Task<IActionResult> ReinstatePackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] ReinstatePackageRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ReinstateMemberPackageCommand(id, packageId, request?.ResumeDate), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Khôi phục gói tập thành công." });
        }

        return result.Error.Code switch
        {
            "MemberPackage.NotFound" => NotFound(new { error = result.Error }),
            "MemberPackage.NotSuspended" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPost("{id:guid}/packages/{packageId:guid}/transfer")]
    public async Task<IActionResult> TransferPackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] TransferPackageRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(TransferMemberPackageCommand.FromRequest(id, packageId, request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Chuyển nhượng gói tập thành công." });
        }

        return result.Error.Code switch
        {
            "MemberPackage.NotFound" => NotFound(new { error = result.Error }),
            "Member.TargetNotFound" => NotFound(new { error = result.Error }),
            "MemberPackage.NotActive" => Conflict(new { error = result.Error }),
            "MemberPackage.InvalidTarget" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("{id:guid}/packages/{packageId:guid}/activate")]
    public async Task<IActionResult> ActivatePackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] ActivatePackageRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ActivateMemberPackageCommand(id, packageId, request?.ActivationDate), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Kích hoạt gói tập thành công." });
        }

        return result.Error.Code switch
        {
            "MemberPackage.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPut("{id:guid}/packages/{packageId:guid}")]
    public async Task<IActionResult> UpdatePackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] UpdateMemberPackageRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(UpdateMemberPackageCommand.FromRequest(id, packageId, request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Cập nhật hợp đồng gói tập thành công." });
        }

        return result.Error.Code switch
        {
            "Member.NotFound" => NotFound(new { error = result.Error }),
            "MemberPackage.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("{id:guid}/packages/{packageId:guid}/cancel")]
    public async Task<IActionResult> CancelPackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] CancelPackageRequest? request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new CancelMemberPackageCommand(id, packageId, request?.Reason), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Hủy hợp đồng thành công." });
        }

        return result.Error.Code switch
        {
            "MemberPackage.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpGet("{id:guid}/checkin-history")]
    public async Task<IActionResult> GetCheckinHistory(
        [FromRoute] Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetMemberCheckinsQuery(id, page, pageSize), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
    }

    [HttpGet("{id:guid}/transactions")]
    public async Task<IActionResult> GetTransactions(
        [FromRoute] Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetMemberTransactionsQuery(id, page, pageSize), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
    }
}

public record ReinstatePackageRequest(DateOnly? ResumeDate);
public record ActivatePackageRequest(DateOnly? ActivationDate = null);
