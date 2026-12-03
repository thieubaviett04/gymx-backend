using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberFaceDetail;

public class GetMemberFaceDetailQueryHandler(
    IMemberRepository memberRepository,
    IUserRepository userRepository,
    IFaceDataRepository faceDataRepository)
    : IRequestHandler<GetMemberFaceDetailQuery, Result<MemberFaceDetailDto>>
{
    public async Task<Result<MemberFaceDetailDto>> Handle(
        GetMemberFaceDetailQuery query,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(query.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<MemberFaceDetailDto>(Error.NotFound("Member.NotFound", "Không tìm thấy hội viên."));
        }

        var user = await userRepository.GetByIdAsync(member.UserId, cancellationToken);
        var faceData = await faceDataRepository.GetByUserIdAsync(member.UserId, cancellationToken);

        string? enrolledByName = null;
        if (faceData?.EnrolledBy is Guid enrolledById)
        {
            var enrolledByUser = await userRepository.GetByIdAsync(enrolledById, cancellationToken);
            enrolledByName = enrolledByUser?.FullName;
        }

        var dto = new MemberFaceDetailDto
        {
            MemberId = member.Id,
            UserId = member.UserId,
            MemberCode = member.MemberCode,
            FullName = user?.FullName ?? string.Empty,
            HasFaceEnrolled = faceData is not null && faceData.Status == "ACTIVE",
            Status = faceData?.Status ?? "NOT_ENROLLED",
            Provider = faceData?.Provider,
            ExternalFaceId = faceData?.ExternalFaceId,
            EnrolledAt = faceData?.EnrolledAt,
            EnrolledBy = faceData?.EnrolledBy,
            EnrolledByName = enrolledByName,
            UpdatedAt = faceData?.LastModifiedDate ?? faceData?.EnrolledAt
        };

        return Result.Success(dto);
    }
}
