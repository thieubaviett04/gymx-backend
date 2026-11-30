using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberPackageAndScheduleExtensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "shift_definitions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "shift_definitions",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxEmployees",
                table: "shift_definitions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "NoteForAdmin",
                table: "member_packages",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuspendedReason",
                table: "member_packages",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "SuspendedUntil",
                table: "member_packages",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TotalSessions",
                table: "member_packages",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TransferredAt",
                table: "member_packages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TransferredToMemberId",
                table: "member_packages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsedSessions",
                table: "member_packages",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAt",
                table: "employee_work_schedules",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "employee_work_schedules",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RejectedAt",
                table: "employee_work_schedules",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RejectedBy",
                table: "employee_work_schedules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "employee_work_schedules",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Code",
                table: "shift_definitions");

            migrationBuilder.DropColumn(
                name: "Color",
                table: "shift_definitions");

            migrationBuilder.DropColumn(
                name: "MaxEmployees",
                table: "shift_definitions");

            migrationBuilder.DropColumn(
                name: "NoteForAdmin",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "SuspendedReason",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "SuspendedUntil",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "TotalSessions",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "TransferredAt",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "TransferredToMemberId",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "UsedSessions",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "employee_work_schedules");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "employee_work_schedules");

            migrationBuilder.DropColumn(
                name: "RejectedAt",
                table: "employee_work_schedules");

            migrationBuilder.DropColumn(
                name: "RejectedBy",
                table: "employee_work_schedules");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "employee_work_schedules");
        }
    }
}
