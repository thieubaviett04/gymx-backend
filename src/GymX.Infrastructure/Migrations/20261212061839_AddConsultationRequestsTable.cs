using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymX.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddConsultationRequestsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "consultation_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    PhoneNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    InterestedPackageId = table.Column<Guid>(type: "uuid", nullable: true),
                    InterestedPackageName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    InterestedTrainerId = table.Column<Guid>(type: "uuid", nullable: true),
                    InterestedTrainerName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    PreferredTimeSlot = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    HandledByEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    HandledByName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    HandledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    StaffNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consultation_requests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_consultation_requests_CreatedDate",
                table: "consultation_requests",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_consultation_requests_PhoneNumber",
                table: "consultation_requests",
                column: "PhoneNumber");

            migrationBuilder.CreateIndex(
                name: "IX_consultation_requests_RequestCode",
                table: "consultation_requests",
                column: "RequestCode",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_consultation_requests_Status",
                table: "consultation_requests",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "consultation_requests");
        }
    }
}
