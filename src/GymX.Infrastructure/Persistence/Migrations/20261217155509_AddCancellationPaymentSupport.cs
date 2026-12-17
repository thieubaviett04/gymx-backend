using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCancellationPaymentSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "InvoiceId",
                table: "member_package_cancellation_histories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "NetCollectableFee",
                table: "member_package_cancellation_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "PaidAmount",
                table: "member_package_cancellation_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "member_package_cancellation_histories",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_member_package_cancellation_histories_InvoiceId",
                table: "member_package_cancellation_histories",
                column: "InvoiceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_member_package_cancellation_histories_InvoiceId",
                table: "member_package_cancellation_histories");

            migrationBuilder.DropColumn(
                name: "InvoiceId",
                table: "member_package_cancellation_histories");

            migrationBuilder.DropColumn(
                name: "NetCollectableFee",
                table: "member_package_cancellation_histories");

            migrationBuilder.DropColumn(
                name: "PaidAmount",
                table: "member_package_cancellation_histories");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "member_package_cancellation_histories");
        }
    }
}
