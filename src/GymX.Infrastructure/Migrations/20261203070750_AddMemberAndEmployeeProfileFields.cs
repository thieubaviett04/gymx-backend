using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberAndEmployeeProfileFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignedEmployeeId",
                table: "members",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerSource",
                table: "members",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NationalId",
                table: "members",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReferredByMemberId",
                table: "members",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InternalNote",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Nickname",
                table: "employees",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_members_AssignedEmployeeId",
                table: "members",
                column: "AssignedEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_members_CustomerSource",
                table: "members",
                column: "CustomerSource");

            migrationBuilder.CreateIndex(
                name: "IX_members_NationalId",
                table: "members",
                column: "NationalId",
                unique: true,
                filter: "\"IsDeleted\" = false AND \"NationalId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_members_AssignedEmployeeId",
                table: "members");

            migrationBuilder.DropIndex(
                name: "IX_members_CustomerSource",
                table: "members");

            migrationBuilder.DropIndex(
                name: "IX_members_NationalId",
                table: "members");

            migrationBuilder.DropColumn(
                name: "AssignedEmployeeId",
                table: "members");

            migrationBuilder.DropColumn(
                name: "CustomerSource",
                table: "members");

            migrationBuilder.DropColumn(
                name: "NationalId",
                table: "members");

            migrationBuilder.DropColumn(
                name: "ReferredByMemberId",
                table: "members");

            migrationBuilder.DropColumn(
                name: "InternalNote",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "Nickname",
                table: "employees");
        }
    }
}
