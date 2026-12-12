using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberViolationCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ViolationCount",
                table: "members",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_member_violations_MemberId_Status",
                table: "member_violations",
                columns: new[] { "MemberId", "Status" });

            migrationBuilder.Sql("""
                UPDATE members m
                SET "ViolationCount" = COALESCE((
                    SELECT COUNT(*)
                    FROM member_violations mv
                    WHERE mv."MemberId" = m."Id" AND mv."Status" = 'APPROVED'
                ), 0);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_member_violations_MemberId_Status",
                table: "member_violations");

            migrationBuilder.DropColumn(
                name: "ViolationCount",
                table: "members");
        }
    }
}
