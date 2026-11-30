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

        builder.Property(m => m.MemberCode).IsRequired().HasMaxLength(20);
        builder.Property(m => m.EmergencyContactName).HasMaxLength(150);
        builder.Property(m => m.EmergencyContactPhone).HasMaxLength(20);
        builder.Property(m => m.MemberStatus).IsRequired().HasMaxLength(20);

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
        
        builder.HasIndex(t => t.MemberId);
        builder.HasIndex(t => t.SoldBy);
        builder.HasIndex(t => t.TicketDate);

        builder.Property(t => t.GuestName).HasMaxLength(150);
        builder.Property(t => t.GuestPhone).HasMaxLength(20);
        builder.Property(t => t.Status).IsRequired().HasMaxLength(20);
        builder.Property(t => t.PriceAtPurchase).HasColumnType("numeric(12,2)");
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
