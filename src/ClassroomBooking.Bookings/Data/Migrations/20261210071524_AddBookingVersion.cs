using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassroomBooking.Bookings.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Bookings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Version",
                table: "Bookings");
        }
    }
}
