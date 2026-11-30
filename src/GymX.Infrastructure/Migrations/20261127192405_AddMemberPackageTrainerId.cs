using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberPackageTrainerId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TrainerId",
                table: "member_packages",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_member_packages_TrainerId",
                table: "member_packages",
                column: "TrainerId");

            migrationBuilder.AddForeignKey(
                name: "FK_member_packages_trainers_TrainerId",
                table: "member_packages",
                column: "TrainerId",
                principalTable: "trainers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_member_packages_trainers_TrainerId",
                table: "member_packages");

            migrationBuilder.DropIndex(
                name: "IX_member_packages_TrainerId",
                table: "member_packages");

            migrationBuilder.DropColumn(
                name: "TrainerId",
                table: "member_packages");
        }
    }
}
