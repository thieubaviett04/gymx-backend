using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberPackageIdAndNotesToTrainingSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MemberPackageId",
                table: "training_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "training_sessions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_training_sessions_MemberPackageId",
                table: "training_sessions",
                column: "MemberPackageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_training_sessions_MemberPackageId",
                table: "training_sessions");

            migrationBuilder.DropColumn(
                name: "MemberPackageId",
                table: "training_sessions");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "training_sessions");
        }
    }
}
