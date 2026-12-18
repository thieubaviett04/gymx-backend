using GymX.Domain.Entities.Packages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymX.Infrastructure.Persistence.Configurations;

public class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("promotions");

        builder.HasKey(p => p.Id);

        builder.HasIndex(p => p.Name)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(p => p.IsActive);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(150);
        builder.Property(p => p.DiscountType).IsRequired().HasMaxLength(20);
        builder.Property(p => p.DiscountValue).HasPrecision(18, 2);
        builder.Property(p => p.IsActive).IsRequired().HasDefaultValue(true);
    }
}
