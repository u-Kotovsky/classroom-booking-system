using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassroomBooking.Schedule.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS citext;");
            migrationBuilder.CreateTable(
                name: "ScheduleSlots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: true),
                    ClassroomId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleSlots", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleSlots_BookingId",
                table: "ScheduleSlots",
                column: "BookingId",
                unique: true,
                filter: "\"BookingId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleSlots_ClassroomId_StartTime_EndTime",
                table: "ScheduleSlots",
                columns: new[] { "ClassroomId", "StartTime", "EndTime" });

            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");
            migrationBuilder.Sql("""
    ALTER TABLE "ScheduleSlots" ADD CONSTRAINT "EX_ScheduleSlots_NoOverlap"
    EXCLUDE USING gist (
        "ClassroomId" WITH =,
        tstzrange("StartTime", "EndTime") WITH &&
    ) WHERE ("Status" <> 'Free');
    """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
    ALTER TABLE "ScheduleSlots" DROP CONSTRAINT IF EXISTS "EX_ScheduleSlots_NoOverlap";
    """);
            migrationBuilder.DropTable(
                name: "ScheduleSlots");
        }
    }
}
