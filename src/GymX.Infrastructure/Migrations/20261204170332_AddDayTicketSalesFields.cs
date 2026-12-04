using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDayTicketSalesFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ApplyVat",
                table: "day_tickets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "day_tickets",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "day_tickets",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelledByName",
                table: "day_tickets",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerType",
                table: "day_tickets",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "InvoiceId",
                table: "day_tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsGrouped",
                table: "day_tickets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "day_tickets",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "day_tickets",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "PriceIncludesVat",
                table: "day_tickets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Quantity",
                table: "day_tickets",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SoldByName",
                table: "day_tickets",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TicketCode",
                table: "day_tickets",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TicketTypeCode",
                table: "day_tickets",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TicketTypeName",
                table: "day_tickets",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "UnitPrice",
                table: "day_tickets",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "day_tickets",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "VatPercent",
                table: "day_tickets",
                type: "numeric(5,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql("""
                UPDATE day_tickets
                SET
                    "TicketCode" = CASE WHEN COALESCE("TicketCode", '') = '' THEN 'DT-' || upper(substr(replace("Id"::text, '-', ''), 1, 8)) ELSE "TicketCode" END,
                    "CustomerType" = CASE WHEN COALESCE("CustomerType", '') = '' THEN CASE WHEN "MemberId" IS NOT NULL THEN 'MEMBER' ELSE 'GUEST' END ELSE "CustomerType" END,
                    "TicketTypeCode" = CASE WHEN COALESCE("TicketTypeCode", '') = '' THEN 'DP-STD' ELSE "TicketTypeCode" END,
                    "TicketTypeName" = CASE WHEN COALESCE("TicketTypeName", '') = '' THEN 'Vé ngày tiêu chuẩn' ELSE "TicketTypeName" END,
                    "Quantity" = CASE WHEN "Quantity" <= 0 THEN 1 ELSE "Quantity" END,
                    "UnitPrice" = CASE WHEN "UnitPrice" <= 0 THEN "PriceAtPurchase" ELSE "UnitPrice" END,
                    "PaymentMethod" = CASE WHEN COALESCE("PaymentMethod", '') = '' THEN 'CASH' ELSE "PaymentMethod" END;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_day_tickets_InvoiceId",
                table: "day_tickets",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_day_tickets_Status",
                table: "day_tickets",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_day_tickets_TicketCode",
                table: "day_tickets",
                column: "TicketCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_day_tickets_InvoiceId",
                table: "day_tickets");

            migrationBuilder.DropIndex(
                name: "IX_day_tickets_Status",
                table: "day_tickets");

            migrationBuilder.DropIndex(
                name: "IX_day_tickets_TicketCode",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "ApplyVat",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "CancelledByName",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "CustomerType",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "InvoiceId",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "IsGrouped",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "PriceIncludesVat",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "Quantity",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "SoldByName",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "TicketCode",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "TicketTypeCode",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "TicketTypeName",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "UnitPrice",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "day_tickets");

            migrationBuilder.DropColumn(
                name: "VatPercent",
                table: "day_tickets");
        }
    }
}
