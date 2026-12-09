using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberViolations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "member_violations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ViolationCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    PenaltyRuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    FineAmount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EvidenceUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RecordedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AppliedPolicy = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    SuspensionDays = table.Column<int>(type: "integer", nullable: true),
                    ReviewNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_member_violations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_member_violations_members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_member_violations_penalty_rules_PenaltyRuleId",
                        column: x => x.PenaltyRuleId,
                        principalTable: "penalty_rules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_member_violations_MemberId",
                table: "member_violations",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_member_violations_OccurredAt",
                table: "member_violations",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_member_violations_PenaltyRuleId",
                table: "member_violations",
                column: "PenaltyRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_member_violations_Status",
                table: "member_violations",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_member_violations_ViolationCode",
                table: "member_violations",
                column: "ViolationCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "member_violations");
        }
    }
}
