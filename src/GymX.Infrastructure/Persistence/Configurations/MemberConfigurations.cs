using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymX.Infrastructure.Persistence.Configurations;

public class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        builder.ToTable("members");
        
        builder.HasIndex(m => m.UserId).IsUnique();
        builder.HasIndex(m => m.MemberCode).IsUnique();
        builder.HasIndex(m => m.NationalId)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"NationalId\" IS NOT NULL");
        builder.HasIndex(m => m.AssignedEmployeeId);
        builder.HasIndex(m => m.CustomerSource);

        builder.Property(m => m.MemberCode).IsRequired().HasMaxLength(20);
        builder.Property(m => m.EmergencyContactName).HasMaxLength(150);
        builder.Property(m => m.EmergencyContactPhone).HasMaxLength(20);
        builder.Property(m => m.EmergencyContactRelation).HasMaxLength(50);
        builder.Property(m => m.NationalId).HasMaxLength(20);
        builder.Property(m => m.Province).HasMaxLength(100);
        builder.Property(m => m.Ward).HasMaxLength(100);
        builder.Property(m => m.CustomerSource).HasMaxLength(30);
        builder.Property(m => m.MemberStatus).IsRequired().HasMaxLength(20);
        builder.Property(m => m.ViolationCount).HasDefaultValue(0);
        builder.Property(m => m.CurrentViolationPolicy)
            .IsRequired()
            .HasMaxLength(30)
            .HasDefaultValue(MemberViolationPolicy.None);

        builder.HasOne<GymX.Domain.Entities.Identity.User>()
            .WithOne()
            .HasForeignKey<Member>(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class MemberPackageConfiguration : IEntityTypeConfiguration<MemberPackage>
{
    public void Configure(EntityTypeBuilder<MemberPackage> builder)
    {
        builder.ToTable("member_packages");
        
        builder.HasIndex(m => new { m.MemberId, m.Status });
        builder.HasIndex(m => m.TrainerId);
        builder.HasIndex(m => m.ContractNumber);

        builder.Property(m => m.Status).IsRequired().HasMaxLength(30);
        builder.Property(m => m.PriceAtPurchase).HasColumnType("numeric(12,2)");
        builder.Property(m => m.DiscountPercent).HasColumnType("numeric(5,2)");
        builder.Property(m => m.DiscountAmount).HasColumnType("numeric(12,2)");
        builder.Property(m => m.FreezeFee).HasColumnType("numeric(12,2)");
        builder.Property(m => m.TransferFee).HasColumnType("numeric(12,2)");
        builder.Property(m => m.ContractNumber).HasMaxLength(50);
        builder.Property(m => m.LastTicketCode).HasMaxLength(50);
        builder.Property(m => m.FeePayer).HasMaxLength(20);
        builder.Property(m => m.Terms).HasMaxLength(2000);
        builder.Property(m => m.SuspendedReason).HasMaxLength(500);
        builder.Property(m => m.NoteForAdmin).HasMaxLength(500);

        builder.HasOne(m => m.Member)
            .WithMany()
            .HasForeignKey(m => m.MemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.Package)
            .WithMany()
            .HasForeignKey(m => m.PackageId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<GymX.Domain.Entities.Employees.Trainer>()
            .WithMany()
            .HasForeignKey(m => m.TrainerId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class DayTicketConfiguration : IEntityTypeConfiguration<DayTicket>
{
    public void Configure(EntityTypeBuilder<DayTicket> builder)
    {
        builder.ToTable("day_tickets");
        
        builder.HasIndex(t => t.TicketCode).IsUnique();
        builder.HasIndex(t => t.MemberId);
        builder.HasIndex(t => t.SoldBy);
        builder.HasIndex(t => t.TicketDate);
        builder.HasIndex(t => t.InvoiceId);
        builder.HasIndex(t => t.Status);

        builder.Property(t => t.TicketCode).IsRequired().HasMaxLength(50);
        builder.Property(t => t.CustomerType).IsRequired().HasMaxLength(20);
        builder.Property(t => t.GuestName).HasMaxLength(150);
        builder.Property(t => t.GuestPhone).HasMaxLength(20);
        builder.Property(t => t.TicketTypeCode).IsRequired().HasMaxLength(50);
        builder.Property(t => t.TicketTypeName).IsRequired().HasMaxLength(150);
        builder.Property(t => t.UnitPrice).HasColumnType("numeric(12,2)");
        builder.Property(t => t.VatPercent).HasColumnType("numeric(5,2)");
        builder.Property(t => t.VatAmount).HasColumnType("numeric(12,2)");
        builder.Property(t => t.PriceAtPurchase).HasColumnType("numeric(12,2)");
        builder.Property(t => t.PaymentMethod).IsRequired().HasMaxLength(30);
        builder.Property(t => t.SoldByName).HasMaxLength(200);
        builder.Property(t => t.Status).IsRequired().HasMaxLength(20);
        builder.Property(t => t.CancelReason).HasMaxLength(500);
        builder.Property(t => t.CancelledByName).HasMaxLength(200);
        builder.Property(t => t.Note).HasMaxLength(500);
    }
}

public class MemberCheckinConfiguration : IEntityTypeConfiguration<MemberCheckin>
{
    public void Configure(EntityTypeBuilder<MemberCheckin> builder)
    {
        builder.ToTable("member_checkins");
        
        builder.HasIndex(c => new { c.MemberId, c.CheckInAt });

        builder.Property(c => c.Method).IsRequired().HasMaxLength(30);
        builder.Property(c => c.Status).IsRequired().HasMaxLength(30);
    }
}

public class MemberPackageRenewalHistoryConfiguration : IEntityTypeConfiguration<MemberPackageRenewalHistory>
{
    public void Configure(EntityTypeBuilder<MemberPackageRenewalHistory> builder)
    {
        builder.ToTable("member_package_renewal_histories");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.TicketCode).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => r.TicketCode).IsUnique();
        builder.Property(r => r.RenewalType).IsRequired().HasMaxLength(30);
        builder.Property(r => r.BasePrice).HasColumnType("numeric(12,2)");
        builder.Property(r => r.DiscountPercent).HasColumnType("numeric(5,2)");
        builder.Property(r => r.DiscountAmount).HasColumnType("numeric(12,2)");
        builder.Property(r => r.VatPercent).HasColumnType("numeric(5,2)");
        builder.Property(r => r.VatAmount).HasColumnType("numeric(12,2)");
        builder.Property(r => r.RenewalFee).HasColumnType("numeric(12,2)");
        builder.Property(r => r.TotalAmount).HasColumnType("numeric(12,2)");
        builder.Property(r => r.PaidAmount).HasColumnType("numeric(12,2)");
        builder.Property(r => r.PaymentMethod).HasMaxLength(30);
        builder.Property(r => r.ReceiptCode).HasMaxLength(50);
        builder.Property(r => r.ActivateImmediately).HasDefaultValue(true);
        builder.Property(r => r.PreviousPackageStatus).HasMaxLength(30);
        builder.Property(r => r.Status).IsRequired().HasMaxLength(30);
        builder.Property(r => r.CreatedByName).HasMaxLength(200);
        builder.Property(r => r.CancelReason).HasMaxLength(500);
        builder.Property(r => r.CancelledByName).HasMaxLength(200);
        builder.HasIndex(r => r.MemberPackageId);
        builder.HasIndex(r => r.MemberId);
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.CreatedDate);
    }
}

public class MemberPackageFreezeHistoryConfiguration : IEntityTypeConfiguration<MemberPackageFreezeHistory>
{
    public void Configure(EntityTypeBuilder<MemberPackageFreezeHistory> builder)
    {
        builder.ToTable("member_package_freeze_histories");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.TicketCode).IsRequired().HasMaxLength(50);
        builder.HasIndex(f => f.TicketCode).IsUnique();
        builder.Property(f => f.FreezeFee).HasColumnType("numeric(12,2)");
        builder.Property(f => f.VatPercent).HasColumnType("numeric(5,2)");
        builder.Property(f => f.VatAmount).HasColumnType("numeric(12,2)");
        builder.Property(f => f.TotalAmount).HasColumnType("numeric(12,2)");
        builder.Property(f => f.PaidAmount).HasColumnType("numeric(12,2)");
        builder.Property(f => f.PaymentMethod).HasMaxLength(30);
        builder.Property(f => f.ReceiptCode).HasMaxLength(50);
        builder.Property(f => f.Reason).HasMaxLength(500);
        builder.Property(f => f.Status).IsRequired().HasMaxLength(30);
        builder.Property(f => f.CreatedByName).HasMaxLength(200);
        builder.Property(f => f.CancelReason).HasMaxLength(500);
        builder.Property(f => f.CancelledByName).HasMaxLength(200);
        builder.HasIndex(f => f.MemberPackageId);
        builder.HasIndex(f => f.MemberId);
        builder.HasIndex(f => f.Status);
        builder.HasIndex(f => f.CreatedDate);
    }
}

public class MemberPackageTransferHistoryConfiguration : IEntityTypeConfiguration<MemberPackageTransferHistory>
{
    public void Configure(EntityTypeBuilder<MemberPackageTransferHistory> builder)
    {
        builder.ToTable("member_package_transfer_histories");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.TicketCode).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => t.TicketCode).IsUnique();
        builder.Property(t => t.NewContractNumber).HasMaxLength(50);
        builder.Property(t => t.SourcePaidSnapshot).HasColumnType("numeric(12,2)");
        builder.Property(t => t.UsedValueSnapshot).HasColumnType("numeric(12,2)");
        builder.Property(t => t.RemainingValueSnapshot).HasColumnType("numeric(12,2)");
        builder.Property(t => t.TransferredDebtAmount).HasColumnType("numeric(12,2)");
        builder.Property(t => t.TransferFee).HasColumnType("numeric(12,2)");
        builder.Property(t => t.TrainerUpgradeFee).HasColumnType("numeric(12,2)");
        builder.Property(t => t.FeePayer).IsRequired().HasMaxLength(20);
        builder.Property(t => t.VatPercent).HasColumnType("numeric(5,2)");
        builder.Property(t => t.VatAmount).HasColumnType("numeric(12,2)");
        builder.Property(t => t.TotalAmount).HasColumnType("numeric(12,2)");
        builder.Property(t => t.PaidAmount).HasColumnType("numeric(12,2)");
        builder.Property(t => t.PaymentMethod).HasMaxLength(30);
        builder.Property(t => t.Reason).HasMaxLength(500);
        builder.Property(t => t.Status).IsRequired().HasMaxLength(30);
        builder.Property(t => t.CreatedByName).HasMaxLength(200);
        builder.Property(t => t.CancelReason).HasMaxLength(500);
        builder.Property(t => t.CancelledByName).HasMaxLength(200);
        builder.HasIndex(t => t.SourceMemberPackageId);
        builder.HasIndex(t => t.TargetMemberPackageId);
        builder.HasIndex(t => t.SourceMemberId);
        builder.HasIndex(t => t.TargetMemberId);
        builder.HasIndex(t => t.Status);
        builder.HasIndex(t => t.CreatedDate);
    }
}

public class MemberPackageCancellationHistoryConfiguration : IEntityTypeConfiguration<MemberPackageCancellationHistory>
{
    public void Configure(EntityTypeBuilder<MemberPackageCancellationHistory> builder)
    {
        builder.ToTable("member_package_cancellation_histories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.TicketCode).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => c.TicketCode).IsUnique();
        builder.Property(c => c.TotalPaidSnapshot).HasColumnType("numeric(12,2)");
        builder.Property(c => c.UsedValueSnapshot).HasColumnType("numeric(12,2)");
        builder.Property(c => c.CancelFee).HasColumnType("numeric(12,2)");
        builder.Property(c => c.NetCollectableFee).HasColumnType("numeric(12,2)");
        builder.Property(c => c.PaidAmount).HasColumnType("numeric(12,2)");
        builder.Property(c => c.PaymentMethod).HasMaxLength(30);
        builder.Property(c => c.RefundAmount).HasColumnType("numeric(12,2)");
        builder.Property(c => c.RefundPaymentMethod).HasMaxLength(30);
        builder.Property(c => c.Reason).HasMaxLength(500);
        builder.Property(c => c.PreviousPackageStatus).HasMaxLength(30);
        builder.Property(c => c.Status).IsRequired().HasMaxLength(30);
        builder.Property(c => c.CreatedByName).HasMaxLength(200);
        builder.Property(c => c.RevokedByName).HasMaxLength(200);
        builder.Property(c => c.RevokeReason).HasMaxLength(500);
        builder.HasIndex(c => c.MemberPackageId);
        builder.HasIndex(c => c.MemberId);
        builder.HasIndex(c => c.InvoiceId);
        builder.HasIndex(c => c.SalesEmployeeId);
        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.CreatedDate);
    }
}

public class MemberViolationConfiguration : IEntityTypeConfiguration<MemberViolation>
{
    public void Configure(EntityTypeBuilder<MemberViolation> builder)
    {
        builder.ToTable("member_violations");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.ViolationCode).IsRequired().HasMaxLength(50);
        builder.HasIndex(v => v.ViolationCode).IsUnique();

        builder.Property(v => v.FineAmount).HasColumnType("numeric(12,2)");
        builder.Property(v => v.EvidenceUrl).HasMaxLength(1000);
        builder.Property(v => v.Note).HasMaxLength(500);
        builder.Property(v => v.Status).IsRequired().HasMaxLength(30);
        builder.Property(v => v.AppliedPolicy).HasMaxLength(30);
        builder.Property(v => v.ReviewNote).HasMaxLength(500);

        builder.HasOne(v => v.Member)
            .WithMany()
            .HasForeignKey(v => v.MemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(v => v.PenaltyRule)
            .WithMany()
            .HasForeignKey(v => v.PenaltyRuleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(v => v.MemberId);
        builder.HasIndex(v => new { v.MemberId, v.Status });
        builder.HasIndex(v => v.PenaltyRuleId);
        builder.HasIndex(v => v.Status);
        builder.HasIndex(v => v.OccurredAt);
    }
}

public class MemberPackageTrainerConfiguration : IEntityTypeConfiguration<MemberPackageTrainer>
{
    public void Configure(EntityTypeBuilder<MemberPackageTrainer> builder)
    {
        builder.ToTable("member_package_trainers");
        builder.HasKey(mpt => mpt.Id);
        builder.HasIndex(mpt => new { mpt.MemberPackageId, mpt.TrainerId }).IsUnique();
    }
}
