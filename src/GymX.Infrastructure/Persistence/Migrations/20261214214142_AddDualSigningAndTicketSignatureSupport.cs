using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDualSigningAndTicketSignatureSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ActivateImmediately",
                table: "member_package_renewal_histories",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PrimarySignedAtUtc",
                table: "electronic_contracts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecondaryMemberEmail",
                table: "electronic_contracts",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SecondaryMemberId",
                table: "electronic_contracts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SecondaryOtpVerifiedAtUtc",
                table: "electronic_contracts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecondarySignatureStoragePath",
                table: "electronic_contracts",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SecondarySignedAtUtc",
                table: "electronic_contracts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecondarySignerIpAddress",
                table: "electronic_contracts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecondarySignerUserAgent",
                table: "electronic_contracts",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SecondarySigningTokenExpiresAtUtc",
                table: "electronic_contracts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecondarySigningTokenHash",
                table: "electronic_contracts",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "electronic_contracts",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateIndex(
                name: "IX_electronic_contracts_SecondaryMemberId",
                table: "electronic_contracts",
                column: "SecondaryMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_electronic_contracts_SecondarySigningTokenHash",
                table: "electronic_contracts",
                column: "SecondarySigningTokenHash",
                unique: true,
                filter: "\"SecondarySigningTokenHash\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_electronic_contracts_SecondaryMemberId",
                table: "electronic_contracts");

            migrationBuilder.DropIndex(
                name: "IX_electronic_contracts_SecondarySigningTokenHash",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "ActivateImmediately",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "PrimarySignedAtUtc",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "SecondaryMemberEmail",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "SecondaryMemberId",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "SecondaryOtpVerifiedAtUtc",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "SecondarySignatureStoragePath",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "SecondarySignedAtUtc",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "SecondarySignerIpAddress",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "SecondarySignerUserAgent",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "SecondarySigningTokenExpiresAtUtc",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "SecondarySigningTokenHash",
                table: "electronic_contracts");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "electronic_contracts");
        }
    }
}
