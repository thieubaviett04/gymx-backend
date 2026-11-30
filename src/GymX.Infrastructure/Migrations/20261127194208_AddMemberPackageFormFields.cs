using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberPackageFormFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BonusDays",
                table: "member_packages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "BonusMonths",
                table: "member_packages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ContractDate",
                table: "member_packages",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContractNumber",
                table: "member_packages",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "CustomerSignedDate",
                table: "member_packages",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount",
                table: "member_packages",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountPercent",
                table: "member_packages",
                type: "numeric(5,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "FeePayer",
                table: "member_packages",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FreezeFee",
                table: "member_packages",
                type: "numeric(12,2)",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FreezeStartDate",
                table: "member_packages",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastTicketCode",
                table: "member_packages",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesEmployeeId",
                table: "member_packages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Terms",
                table: "member_packages",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TransferFee",
                table: "member_packages",
                type: "numeric(12,2)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_member_packages_ContractNumber",
                table: "member_packages",
                column: "ContractNumber");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_member_packages_ContractNumber",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "BonusDays",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "BonusMonths",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "ContractDate",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "ContractNumber",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "CustomerSignedDate",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "DiscountPercent",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "FeePayer",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "FreezeFee",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "FreezeStartDate",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "LastTicketCode",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "SalesEmployeeId",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "Terms",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "TransferFee",
                table: "member_packages");
        }
    }
}
