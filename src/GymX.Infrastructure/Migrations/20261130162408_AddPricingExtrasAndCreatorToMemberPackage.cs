using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    public partial class AddPricingExtrasAndCreatorToMemberPackage : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ActivatedAt",
                table: "member_packages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ApplyVat",
                table: "member_packages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "BonusSessions",
                table: "member_packages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "BranchName",
                table: "member_packages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "member_packages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "member_packages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelledByName",
                table: "member_packages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyAddress",
                table: "member_packages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyEmail",
                table: "member_packages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyName",
                table: "member_packages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyTaxCode",
                table: "member_packages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CouponCode",
                table: "member_packages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpectedStartDate",
                table: "member_packages",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiredAt",
                table: "member_packages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromotionName",
                table: "member_packages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "member_packages",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "VatPercent",
                table: "member_packages",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "MemberPackageFreezeHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberPackageId = table.Column<Guid>(type: "uuid", nullable: false),
                    FreezeNumber = table.Column<int>(type: "integer", nullable: false),
                    FreezeStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ResumeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ActualResumeDate = table.Column<DateOnly>(type: "date", nullable: true),
                    FreezeDays = table.Column<int>(type: "integer", nullable: false),
                    FreezeFee = table.Column<decimal>(type: "numeric", nullable: false),
                    ReceiptCode = table.Column<string>(type: "text", nullable: true),
                    Reason = table.Column<string>(type: "text", nullable: true),
                    Note = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberPackageFreezeHistories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MemberPackageRenewalHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberPackageId = table.Column<Guid>(type: "uuid", nullable: false),
                    RenewalNumber = table.Column<int>(type: "integer", nullable: false),
                    PreviousEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    NewEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AddedMonths = table.Column<int>(type: "integer", nullable: false),
                    AddedDays = table.Column<int>(type: "integer", nullable: false),
                    AddedSessions = table.Column<int>(type: "integer", nullable: false),
                    RenewalFee = table.Column<decimal>(type: "numeric", nullable: false),
                    ReceiptCode = table.Column<string>(type: "text", nullable: true),
                    Note = table.Column<string>(type: "text", nullable: true),
                    CreatedByName = table.Column<string>(type: "text", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberPackageRenewalHistories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MemberPackageTrainers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberPackageId = table.Column<Guid>(type: "uuid", nullable: false),
                    TrainerId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsPrimary = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberPackageTrainers", x => x.Id);
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MemberPackageFreezeHistories");

            migrationBuilder.DropTable(
                name: "MemberPackageRenewalHistories");

            migrationBuilder.DropTable(
                name: "MemberPackageTrainers");

            migrationBuilder.DropColumn(
                name: "ActivatedAt",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "ApplyVat",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "BonusSessions",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "BranchName",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "CancelledByName",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "CompanyAddress",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "CompanyEmail",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "CompanyName",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "CompanyTaxCode",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "CouponCode",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "ExpectedStartDate",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "ExpiredAt",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "PromotionName",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "VatPercent",
                table: "member_packages");
        }
    }
}
