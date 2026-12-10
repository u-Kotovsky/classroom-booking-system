using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassroomBooking.Schedule.Data.Migrations
{
    /// <inheritdoc />
    public partial class MakeSlotBookingIdNullable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ScheduleSlots_BookingId",
                table: "ScheduleSlots");

            migrationBuilder.AlterColumn<Guid>(
                name: "BookingId",
                table: "ScheduleSlots",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "TEXT");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleSlots_BookingId",
                table: "ScheduleSlots",
                column: "BookingId",
                unique: true,
                filter: "BookingId IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ScheduleSlots_BookingId",
                table: "ScheduleSlots");

            migrationBuilder.AlterColumn<Guid>(
                name: "BookingId",
                table: "ScheduleSlots",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleSlots_BookingId",
                table: "ScheduleSlots",
                column: "BookingId",
                unique: true);
        }
    }
}
