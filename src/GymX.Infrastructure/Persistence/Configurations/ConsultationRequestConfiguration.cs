using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymX.Infrastructure.Persistence.Configurations;

public class ConsultationRequestConfiguration : IEntityTypeConfiguration<ConsultationRequest>
{
    public void Configure(EntityTypeBuilder<ConsultationRequest> builder)
    {
        builder.ToTable("consultation_requests");
        builder.HasKey(request => request.Id);

        builder.Property(request => request.RequestCode).IsRequired().HasMaxLength(32);
        builder.HasIndex(request => request.RequestCode)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        builder.Property(request => request.FullName).IsRequired().HasMaxLength(150);
        builder.Property(request => request.PhoneNumber).IsRequired().HasMaxLength(20);
        builder.Property(request => request.Email).HasMaxLength(150);
        builder.Property(request => request.InterestedPackageName).HasMaxLength(200);
        builder.Property(request => request.InterestedTrainerName).HasMaxLength(150);
        builder.Property(request => request.PreferredTimeSlot).IsRequired().HasMaxLength(30);
        builder.Property(request => request.AppointmentAt);
        builder.Property(request => request.Source)
            .IsRequired()
            .HasMaxLength(30)
            .HasDefaultValue(ConsultationSource.Website);
        builder.Property(request => request.Note).HasMaxLength(1000);
        builder.Property(request => request.Status).IsRequired().HasMaxLength(30);
        builder.Property(request => request.HandledByName).HasMaxLength(150);
        builder.Property(request => request.StaffNote).HasMaxLength(1000);

        builder.HasIndex(request => request.PhoneNumber);
        builder.HasIndex(request => request.Status);
        builder.HasIndex(request => request.Source);
        builder.HasIndex(request => request.AppointmentAt);
        builder.HasIndex(request => request.CreatedDate);
    }
}
