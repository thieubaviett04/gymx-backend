using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesEmployeeIdToContractCancellations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SalesEmployeeId",
                table: "member_package_cancellation_histories",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_member_package_cancellation_histories_SalesEmployeeId",
                table: "member_package_cancellation_histories",
                column: "SalesEmployeeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_member_package_cancellation_histories_SalesEmployeeId",
                table: "member_package_cancellation_histories");

            migrationBuilder.DropColumn(
                name: "SalesEmployeeId",
                table: "member_package_cancellation_histories");
        }
    }
}
