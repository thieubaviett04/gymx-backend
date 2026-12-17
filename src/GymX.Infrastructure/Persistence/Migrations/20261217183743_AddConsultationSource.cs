using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddConsultationSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "consultation_requests",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "WEBSITE");

            migrationBuilder.CreateIndex(
                name: "IX_consultation_requests_Source",
                table: "consultation_requests",
                column: "Source");

            migrationBuilder.Sql("""
                UPDATE consultation_requests
                SET "Source" = 'AI_ASSISTANT',
                    "Note" = NULLIF(BTRIM(REGEXP_REPLACE(COALESCE("Note", ''), '^\[Trợ lý AI\]\s*', '', 'i')), '')
                WHERE "Note" ILIKE '[Trợ lý AI]%';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_consultation_requests_Source",
                table: "consultation_requests");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "consultation_requests");
        }
    }
}
