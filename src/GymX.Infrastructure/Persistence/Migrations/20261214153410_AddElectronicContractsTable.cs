using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddElectronicContractsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "electronic_contracts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ReferenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContractNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TemplateVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ContractSnapshotJson = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SigningTokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    SigningTokenExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    MemberEmail = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    OtpVerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CustomerSignatureStoragePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    SignerIpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    SignerUserAgent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    SignedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SignedPdfStoragePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DocumentHashSha256 = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    CertificateSubject = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CertificateIssuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CertificateThumbprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    CertificateSerialNumber = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    SignatureAlgorithm = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_electronic_contracts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_electronic_contracts_ContractNumber",
                table: "electronic_contracts",
                column: "ContractNumber");

            migrationBuilder.CreateIndex(
                name: "IX_electronic_contracts_DocumentHashSha256",
                table: "electronic_contracts",
                column: "DocumentHashSha256");

            migrationBuilder.CreateIndex(
                name: "IX_electronic_contracts_DocumentType_ReferenceId",
                table: "electronic_contracts",
                columns: new[] { "DocumentType", "ReferenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_electronic_contracts_MemberId",
                table: "electronic_contracts",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_electronic_contracts_SigningTokenHash",
                table: "electronic_contracts",
                column: "SigningTokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_electronic_contracts_Status",
                table: "electronic_contracts",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "electronic_contracts");
        }
    }
}
