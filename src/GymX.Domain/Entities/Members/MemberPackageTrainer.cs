using GymX.Domain.Common.Models;

namespace GymX.Domain.Entities.Members;

public class MemberPackageTrainer : EntityBase
{
    public Guid MemberPackageId { get; private set; }
    public Guid TrainerId { get; private set; }
    public bool IsPrimary { get; private set; }

    protected MemberPackageTrainer() { }

    public static MemberPackageTrainer Create(Guid memberPackageId, Guid trainerId, bool isPrimary = false)
    {
        return new MemberPackageTrainer
        {
            MemberPackageId = memberPackageId,
            TrainerId = trainerId,
            IsPrimary = isPrimary
        };
    }
}

