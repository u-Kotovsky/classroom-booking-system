using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassroomBooking.Classrooms.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddClassroomEquipment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Equipment",
                table: "Classrooms",
                type: "TEXT",
                maxLength: 512,
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "Classrooms",
                keyColumn: "Id",
                keyValue: new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f"),
                column: "Equipment",
                value: "");

            migrationBuilder.UpdateData(
                table: "Classrooms",
                keyColumn: "Id",
                keyValue: new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c40"),
                column: "Equipment",
                value: "");

            migrationBuilder.UpdateData(
                table: "Classrooms",
                keyColumn: "Id",
                keyValue: new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c41"),
                column: "Equipment",
                value: "");

            migrationBuilder.UpdateData(
                table: "Classrooms",
                keyColumn: "Id",
                keyValue: new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42"),
                column: "Equipment",
                value: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Equipment",
                table: "Classrooms");
        }
    }
}
