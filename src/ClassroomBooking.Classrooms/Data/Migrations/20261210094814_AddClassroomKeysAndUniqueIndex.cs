using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassroomBooking.Classrooms.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddClassroomKeysAndUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BuildingKey",
                table: "Classrooms",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "NameKey",
                table: "Classrooms",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "Classrooms",
                keyColumn: "Id",
                keyValue: new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f"),
                columns: new[] { "BuildingKey", "NameKey" },
                values: new object[] { "Корпус А", "А-101" });

            migrationBuilder.UpdateData(
                table: "Classrooms",
                keyColumn: "Id",
                keyValue: new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c40"),
                columns: new[] { "BuildingKey", "NameKey" },
                values: new object[] { "Корпус А", "А-205" });

            migrationBuilder.UpdateData(
                table: "Classrooms",
                keyColumn: "Id",
                keyValue: new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c41"),
                columns: new[] { "BuildingKey", "NameKey" },
                values: new object[] { "Корпус Б", "Б-310" });

            migrationBuilder.UpdateData(
                table: "Classrooms",
                keyColumn: "Id",
                keyValue: new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42"),
                columns: new[] { "BuildingKey", "NameKey" },
                values: new object[] { "Корпус Б", "Б-102" });

            migrationBuilder.CreateIndex(
                name: "IX_Classrooms_BuildingKey_NameKey",
                table: "Classrooms",
                columns: new[] { "BuildingKey", "NameKey" },
                unique: true);

            migrationBuilder.Sql("UPDATE Classrooms SET NameKey = upper(Name), BuildingKey = upper(Building);");
            migrationBuilder.Sql("UPDATE Classrooms SET BuildingKey = 'КОРПУС А' WHERE Building = 'Корпус А';");
            migrationBuilder.Sql("UPDATE Classrooms SET BuildingKey = 'КОРПУС Б' WHERE Building = 'Корпус Б';");
            migrationBuilder.Sql("UPDATE Classrooms SET Status = 'Available' WHERE Status = 'Reserved';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Classrooms_BuildingKey_NameKey",
                table: "Classrooms");

            migrationBuilder.DropColumn(
                name: "BuildingKey",
                table: "Classrooms");

            migrationBuilder.DropColumn(
                name: "NameKey",
                table: "Classrooms");
        }
    }
}
