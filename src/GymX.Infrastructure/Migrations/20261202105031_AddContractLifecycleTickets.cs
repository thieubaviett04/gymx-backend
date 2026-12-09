using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddContractLifecycleTickets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_MemberPackageRenewalHistories",
                table: "MemberPackageRenewalHistories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MemberPackageFreezeHistories",
                table: "MemberPackageFreezeHistories");

            migrationBuilder.RenameTable(
                name: "MemberPackageRenewalHistories",
                newName: "member_package_renewal_histories");

            migrationBuilder.RenameTable(
                name: "MemberPackageFreezeHistories",
                newName: "member_package_freeze_histories");

            migrationBuilder.AlterColumn<decimal>(
                name: "RenewalFee",
                table: "member_package_renewal_histories",
                type: "numeric(12,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AlterColumn<string>(
                name: "ReceiptCode",
                table: "member_package_renewal_histories",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CreatedByName",
                table: "member_package_renewal_histories",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ApplyVat",
                table: "member_package_renewal_histories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "BasePrice",
                table: "member_package_renewal_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "member_package_renewal_histories",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "member_package_renewal_histories",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelledByName",
                table: "member_package_renewal_histories",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount",
                table: "member_package_renewal_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountPercent",
                table: "member_package_renewal_histories",
                type: "numeric(5,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExtensionDate",
                table: "member_package_renewal_histories",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<Guid>(
                name: "InvoiceId",
                table: "member_package_renewal_histories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MemberId",
                table: "member_package_renewal_histories",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateOnly>(
                name: "NewStartDate",
                table: "member_package_renewal_histories",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<decimal>(
                name: "PaidAmount",
                table: "member_package_renewal_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "member_package_renewal_histories",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviousPackageStatus",
                table: "member_package_renewal_histories",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateOnly>(
                name: "PreviousStartDate",
                table: "member_package_renewal_histories",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<bool>(
                name: "PriceIncludesVat",
                table: "member_package_renewal_histories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RenewalType",
                table: "member_package_renewal_histories",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "SalesEmployeeId",
                table: "member_package_renewal_histories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "member_package_renewal_histories",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TicketCode",
                table: "member_package_renewal_histories",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "TotalAmount",
                table: "member_package_renewal_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "member_package_renewal_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "VatPercent",
                table: "member_package_renewal_histories",
                type: "numeric(5,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "member_package_freeze_histories",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "ReceiptCode",
                table: "member_package_freeze_histories",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Reason",
                table: "member_package_freeze_histories",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "FreezeFee",
                table: "member_package_freeze_histories",
                type: "numeric(12,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AddColumn<int>(
                name: "AddedExtensionDays",
                table: "member_package_freeze_histories",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "ApplyVat",
                table: "member_package_freeze_histories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "member_package_freeze_histories",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "member_package_freeze_histories",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelledByName",
                table: "member_package_freeze_histories",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedByName",
                table: "member_package_freeze_histories",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FreezeMonths",
                table: "member_package_freeze_histories",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "InvoiceId",
                table: "member_package_freeze_histories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MemberId",
                table: "member_package_freeze_histories",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<decimal>(
                name: "PaidAmount",
                table: "member_package_freeze_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "member_package_freeze_histories",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PriceIncludesVat",
                table: "member_package_freeze_histories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesEmployeeId",
                table: "member_package_freeze_histories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TicketCode",
                table: "member_package_freeze_histories",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "TotalAmount",
                table: "member_package_freeze_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "member_package_freeze_histories",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "VatPercent",
                table: "member_package_freeze_histories",
                type: "numeric(5,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddPrimaryKey(
                name: "PK_member_package_renewal_histories",
                table: "member_package_renewal_histories",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_member_package_freeze_histories",
                table: "member_package_freeze_histories",
                column: "Id");

            migrationBuilder.CreateTable(
                name: "member_package_cancellation_histories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    MemberPackageId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    CancelDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalPaidSnapshot = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    UsedValueSnapshot = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    CancelFee = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    RefundAmount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    RefundDate = table.Column<DateOnly>(type: "date", nullable: true),
                    RefundPaymentMethod = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    ExpenseId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Note = table.Column<string>(type: "text", nullable: true),
                    PreviousPackageStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CreatedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevokedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RevokeReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_member_package_cancellation_histories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "member_package_transfer_histories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SourceMemberPackageId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetMemberPackageId = table.Column<Guid>(type: "uuid", nullable: true),
                    SequentialPackageId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourceMemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetMemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    TransferDate = table.Column<DateOnly>(type: "date", nullable: false),
                    NewContractNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    RemainingDays = table.Column<int>(type: "integer", nullable: false),
                    RemainingSessions = table.Column<int>(type: "integer", nullable: true),
                    SourcePaidSnapshot = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    UsedValueSnapshot = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    RemainingValueSnapshot = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    TransferredDebtAmount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    NewStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    NewEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TransferFee = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    FeePayer = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ApplyVat = table.Column<bool>(type: "boolean", nullable: false),
                    VatPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    VatAmount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    PriceIncludesVat = table.Column<bool>(type: "boolean", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    PaidAmount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    PaymentMethod = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    SalesEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActivateImmediately = table.Column<bool>(type: "boolean", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Note = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CreatedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CancelledByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_member_package_transfer_histories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_member_package_renewal_histories_CreatedDate",
                table: "member_package_renewal_histories",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_renewal_histories_MemberId",
                table: "member_package_renewal_histories",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_renewal_histories_MemberPackageId",
                table: "member_package_renewal_histories",
                column: "MemberPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_renewal_histories_Status",
                table: "member_package_renewal_histories",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_renewal_histories_TicketCode",
                table: "member_package_renewal_histories",
                column: "TicketCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_member_package_freeze_histories_CreatedDate",
                table: "member_package_freeze_histories",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_freeze_histories_MemberId",
                table: "member_package_freeze_histories",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_freeze_histories_MemberPackageId",
                table: "member_package_freeze_histories",
                column: "MemberPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_freeze_histories_Status",
                table: "member_package_freeze_histories",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_freeze_histories_TicketCode",
                table: "member_package_freeze_histories",
                column: "TicketCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_member_package_cancellation_histories_CreatedDate",
                table: "member_package_cancellation_histories",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_cancellation_histories_MemberId",
                table: "member_package_cancellation_histories",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_cancellation_histories_MemberPackageId",
                table: "member_package_cancellation_histories",
                column: "MemberPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_cancellation_histories_Status",
                table: "member_package_cancellation_histories",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_cancellation_histories_TicketCode",
                table: "member_package_cancellation_histories",
                column: "TicketCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_member_package_transfer_histories_CreatedDate",
                table: "member_package_transfer_histories",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_transfer_histories_SourceMemberId",
                table: "member_package_transfer_histories",
                column: "SourceMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_transfer_histories_SourceMemberPackageId",
                table: "member_package_transfer_histories",
                column: "SourceMemberPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_transfer_histories_Status",
                table: "member_package_transfer_histories",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_transfer_histories_TargetMemberId",
                table: "member_package_transfer_histories",
                column: "TargetMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_transfer_histories_TargetMemberPackageId",
                table: "member_package_transfer_histories",
                column: "TargetMemberPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_member_package_transfer_histories_TicketCode",
                table: "member_package_transfer_histories",
                column: "TicketCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "member_package_cancellation_histories");

            migrationBuilder.DropTable(
                name: "member_package_transfer_histories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_member_package_renewal_histories",
                table: "member_package_renewal_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_renewal_histories_CreatedDate",
                table: "member_package_renewal_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_renewal_histories_MemberId",
                table: "member_package_renewal_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_renewal_histories_MemberPackageId",
                table: "member_package_renewal_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_renewal_histories_Status",
                table: "member_package_renewal_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_renewal_histories_TicketCode",
                table: "member_package_renewal_histories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_member_package_freeze_histories",
                table: "member_package_freeze_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_freeze_histories_CreatedDate",
                table: "member_package_freeze_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_freeze_histories_MemberId",
                table: "member_package_freeze_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_freeze_histories_MemberPackageId",
                table: "member_package_freeze_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_freeze_histories_Status",
                table: "member_package_freeze_histories");

            migrationBuilder.DropIndex(
                name: "IX_member_package_freeze_histories_TicketCode",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "ApplyVat",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "BasePrice",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "CancelledByName",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "DiscountPercent",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "ExtensionDate",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "InvoiceId",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "MemberId",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "NewStartDate",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "PaidAmount",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "PreviousPackageStatus",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "PreviousStartDate",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "PriceIncludesVat",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "RenewalType",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "SalesEmployeeId",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "TicketCode",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "TotalAmount",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "VatPercent",
                table: "member_package_renewal_histories");

            migrationBuilder.DropColumn(
                name: "AddedExtensionDays",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "ApplyVat",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "CancelledByName",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "CreatedByName",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "FreezeMonths",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "InvoiceId",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "MemberId",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "PaidAmount",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "PriceIncludesVat",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "SalesEmployeeId",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "TicketCode",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "TotalAmount",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "member_package_freeze_histories");

            migrationBuilder.DropColumn(
                name: "VatPercent",
                table: "member_package_freeze_histories");

            migrationBuilder.RenameTable(
                name: "member_package_renewal_histories",
                newName: "MemberPackageRenewalHistories");

            migrationBuilder.RenameTable(
                name: "member_package_freeze_histories",
                newName: "MemberPackageFreezeHistories");

            migrationBuilder.AlterColumn<decimal>(
                name: "RenewalFee",
                table: "MemberPackageRenewalHistories",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,2)");

            migrationBuilder.AlterColumn<string>(
                name: "ReceiptCode",
                table: "MemberPackageRenewalHistories",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CreatedByName",
                table: "MemberPackageRenewalHistories",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "MemberPackageFreezeHistories",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.AlterColumn<string>(
                name: "ReceiptCode",
                table: "MemberPackageFreezeHistories",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Reason",
                table: "MemberPackageFreezeHistories",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "FreezeFee",
                table: "MemberPackageFreezeHistories",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,2)");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MemberPackageRenewalHistories",
                table: "MemberPackageRenewalHistories",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MemberPackageFreezeHistories",
                table: "MemberPackageFreezeHistories",
                column: "Id");
        }
    }
}
