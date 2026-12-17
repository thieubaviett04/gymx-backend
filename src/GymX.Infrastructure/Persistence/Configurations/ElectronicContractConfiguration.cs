using GymX.Domain.Entities.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymX.Infrastructure.Persistence.Configurations;

public class ElectronicContractConfiguration : IEntityTypeConfiguration<ElectronicContract>
{
    public void Configure(EntityTypeBuilder<ElectronicContract> builder)
    {
        builder.ToTable("electronic_contracts");
        builder.HasKey(contract => contract.Id);
        builder.Ignore(contract => contract.DomainEvents);

        builder.Property(contract => contract.DocumentType).IsRequired().HasMaxLength(40);
        builder.Property(contract => contract.ContractNumber).IsRequired().HasMaxLength(64);
        builder.Property(contract => contract.TemplateVersion).IsRequired().HasMaxLength(20);
        builder.Property(contract => contract.ContractSnapshotJson).IsRequired();
        builder.Property(contract => contract.Status).IsRequired().HasMaxLength(32);

        builder.Property(contract => contract.SigningTokenHash).IsRequired().HasMaxLength(128);
        builder.Property(contract => contract.MemberEmail).IsRequired().HasMaxLength(150);

        builder.Property(contract => contract.CustomerSignatureStoragePath).HasMaxLength(500);
        builder.Property(contract => contract.SignerIpAddress).HasMaxLength(64);
        builder.Property(contract => contract.SignerUserAgent).HasMaxLength(512);

        builder.Property(contract => contract.SecondaryMemberEmail).HasMaxLength(150);
        builder.Property(contract => contract.SecondarySigningTokenHash).HasMaxLength(128);
        builder.Property(contract => contract.SecondarySignatureStoragePath).HasMaxLength(500);
        builder.Property(contract => contract.SecondarySignerIpAddress).HasMaxLength(64);
        builder.Property(contract => contract.SecondarySignerUserAgent).HasMaxLength(512);

        builder.Property(contract => contract.SignedPdfStoragePath).HasMaxLength(500);
        builder.Property(contract => contract.DocumentHashSha256).HasMaxLength(128);
        builder.Property(contract => contract.CertificateSubject).HasMaxLength(500);
        builder.Property(contract => contract.CertificateIssuer).HasMaxLength(500);
        builder.Property(contract => contract.CertificateThumbprint).HasMaxLength(128);
        builder.Property(contract => contract.CertificateSerialNumber).HasMaxLength(128);
        builder.Property(contract => contract.SignatureAlgorithm).HasMaxLength(100);

        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasIndex(contract => contract.SigningTokenHash).IsUnique();
        builder.HasIndex(contract => contract.SecondarySigningTokenHash)
            .IsUnique()
            .HasFilter("\"SecondarySigningTokenHash\" IS NOT NULL");
        builder.HasIndex(contract => new { contract.DocumentType, contract.ReferenceId });
        builder.HasIndex(contract => contract.ContractNumber);
        builder.HasIndex(contract => contract.DocumentHashSha256);
        builder.HasIndex(contract => contract.MemberId);
        builder.HasIndex(contract => contract.SecondaryMemberId);
        builder.HasIndex(contract => contract.Status);
    }
}
