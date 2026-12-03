using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.RegisterMemberFace;

public record RegisterMemberFaceCommand(
    Guid MemberId,
    byte[] ImageBytes,
    string FileName,
    string ContentType,
    long FileSize
) : IRequest<Result<MemberFaceDetailDto>>;
