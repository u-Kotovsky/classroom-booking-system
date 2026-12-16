using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ClassroomBooking.Classrooms.Migrations
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Classrooms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NameKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Building = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    BuildingKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Equipment = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Classrooms", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Classrooms",
                columns: new[] { "Id", "Building", "BuildingKey", "Capacity", "Equipment", "Name", "NameKey", "Status", "Type" },
                values: new object[,]
                {
                    { new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f"), "Корпус А", "КОРПУС А", 30, "", "А-101", "А-101", "Available", "Лекционная" },
                    { new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c40"), "Корпус А", "КОРПУС А", 15, "", "А-205", "А-205", "Available", "Семинарная" },
                    { new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c41"), "Корпус Б", "КОРПУС Б", 20, "", "Б-310", "Б-310", "Available", "Компьютерный класс" },
                    { new Guid("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42"), "Корпус Б", "КОРПУС Б", 25, "", "Б-102", "Б-102", "Maintenance", "Лабораторная" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Classrooms_Building",
                table: "Classrooms",
                column: "Building");

            migrationBuilder.CreateIndex(
                name: "IX_Classrooms_BuildingKey_NameKey",
                table: "Classrooms",
                columns: new[] { "BuildingKey", "NameKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Classrooms_Type",
                table: "Classrooms",
                column: "Type");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Classrooms");
        }
    }
}
