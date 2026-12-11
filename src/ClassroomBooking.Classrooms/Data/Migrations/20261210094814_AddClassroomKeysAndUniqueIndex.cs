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
                name: "BuildingKey", table: "Classrooms", type: "TEXT",
                maxLength: 64, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "NameKey", table: "Classrooms", type: "TEXT",
                maxLength: 64, nullable: false, defaultValue: "");

            migrationBuilder.Sql("UPDATE Classrooms SET NameKey = upper(trim(Name)), BuildingKey = upper(trim(Building));");
            migrationBuilder.Sql("UPDATE Classrooms SET BuildingKey = 'КОРПУС А' WHERE Building = 'Корпус А';");
            migrationBuilder.Sql("UPDATE Classrooms SET BuildingKey = 'КОРПУС Б' WHERE Building = 'Корпус Б';");

            // Устаревшее состояние модели: Reserved исключено (ADR-008 §2).
            migrationBuilder.Sql("UPDATE Classrooms SET Status = 'Available' WHERE Status = 'Reserved';");

            // Понятная диагностика вместо безымянного "UNIQUE constraint failed".
            // RAISE доступен только внутри триггера, поэтому используется временный сторож.
            migrationBuilder.Sql("""
CREATE TEMP TABLE _classroom_upgrade_guard(Id INTEGER);
CREATE TEMP TRIGGER _classroom_upgrade_guard_abort
BEFORE INSERT ON _classroom_upgrade_guard
BEGIN
SELECT RAISE(ABORT, 'CLASSROOM_DUPLICATE_CONFLICT: в каталоге есть аудитории с одинаковым названием в одном здании. Переименуйте или объедините дубли и повторите обновление.');
END;
INSERT INTO _classroom_upgrade_guard(Id)
SELECT 1 FROM Classrooms GROUP BY BuildingKey, NameKey HAVING COUNT(*) > 1 LIMIT 1;
DROP TABLE _classroom_upgrade_guard;
""");

            migrationBuilder.CreateIndex(
                name: "IX_Classrooms_BuildingKey_NameKey",
                table: "Classrooms",
                columns: new[] { "BuildingKey", "NameKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_Classrooms_BuildingKey_NameKey", table: "Classrooms");
            migrationBuilder.DropColumn(name: "BuildingKey", table: "Classrooms");
            migrationBuilder.DropColumn(name: "NameKey", table: "Classrooms");
        }
    }
}
