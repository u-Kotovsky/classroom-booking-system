using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassroomBooking.Bookings.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSlotBookingConsistency : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Пересоздание ScheduleSlots удаляет её триггеры. Восстанавливаем всё идемпотентно.
            migrationBuilder.Sql("""
CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_NoOverlap_Insert
AFTER INSERT ON ScheduleSlots
WHEN NEW.Status <> 'Free'
BEGIN
SELECT RAISE(ABORT, 'SCHEDULE_OVERLAP')
WHERE EXISTS (
SELECT 1 FROM ScheduleSlots AS s
WHERE s.Id <> NEW.Id AND s.ClassroomId = NEW.ClassroomId
AND s.Status <> 'Free'
AND s.StartTime < NEW.EndTime AND NEW.StartTime < s.EndTime);
END;

CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_NoOverlap_Update
AFTER UPDATE ON ScheduleSlots
WHEN NEW.Status <> 'Free'
BEGIN
SELECT RAISE(ABORT, 'SCHEDULE_OVERLAP')
WHERE EXISTS (
SELECT 1 FROM ScheduleSlots AS s
WHERE s.Id <> NEW.Id AND s.ClassroomId = NEW.ClassroomId
AND s.Status <> 'Free'
AND s.StartTime < NEW.EndTime AND NEW.StartTime < s.EndTime);
END;

CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_Classroom_Insert
BEFORE INSERT ON ScheduleSlots
WHEN NOT EXISTS (SELECT 1 FROM Classrooms WHERE Id = NEW.ClassroomId)
BEGIN SELECT RAISE(ABORT, 'FK_SLOT_CLASSROOM'); END;

CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_Classroom_Update
BEFORE UPDATE OF ClassroomId ON ScheduleSlots
WHEN NOT EXISTS (SELECT 1 FROM Classrooms WHERE Id = NEW.ClassroomId)
BEGIN SELECT RAISE(ABORT, 'FK_SLOT_CLASSROOM'); END;

CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_Booking_Insert
BEFORE INSERT ON ScheduleSlots
WHEN NEW.BookingId IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM Bookings WHERE Id = NEW.BookingId)
BEGIN SELECT RAISE(ABORT, 'FK_SLOT_BOOKING'); END;
""");

            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_ScheduleSlots_Booking_Update;");
            migrationBuilder.Sql("""
CREATE TRIGGER trg_ScheduleSlots_Booking_Update
BEFORE UPDATE OF BookingId, ClassroomId, StartTime, EndTime ON ScheduleSlots
WHEN NEW.BookingId IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM Bookings WHERE Id = NEW.BookingId)
BEGIN SELECT RAISE(ABORT, 'FK_SLOT_BOOKING'); END;
""");

            // Соответствие проверяется только когда оба связанных объекта существуют:
            // иначе код ошибки должен выдавать FK-триггер, а порядок срабатывания не гарантирован.
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_ScheduleSlots_BookingMatch_Insert;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_ScheduleSlots_BookingMatch_Update;");
            migrationBuilder.Sql("""
CREATE TRIGGER trg_ScheduleSlots_BookingMatch_Insert
BEFORE INSERT ON ScheduleSlots
WHEN NEW.BookingId IS NOT NULL
AND EXISTS (SELECT 1 FROM Bookings WHERE Id = NEW.BookingId)
AND EXISTS (SELECT 1 FROM Classrooms WHERE Id = NEW.ClassroomId)
BEGIN
SELECT RAISE(ABORT, 'SLOT_BOOKING_MISMATCH')
WHERE NOT EXISTS (
SELECT 1 FROM Bookings AS b
WHERE b.Id = NEW.BookingId
AND b.ClassroomId = NEW.ClassroomId
AND b.StartTime IS NEW.StartTime
AND b.EndTime IS NEW.EndTime);
END;

CREATE TRIGGER trg_ScheduleSlots_BookingMatch_Update
BEFORE UPDATE OF BookingId, ClassroomId, StartTime, EndTime ON ScheduleSlots
WHEN NEW.BookingId IS NOT NULL
AND EXISTS (SELECT 1 FROM Bookings WHERE Id = NEW.BookingId)
AND EXISTS (SELECT 1 FROM Classrooms WHERE Id = NEW.ClassroomId)
BEGIN
SELECT RAISE(ABORT, 'SLOT_BOOKING_MISMATCH')
WHERE NOT EXISTS (
SELECT 1 FROM Bookings AS b
WHERE b.Id = NEW.BookingId
AND b.ClassroomId = NEW.ClassroomId
AND b.StartTime IS NEW.StartTime
AND b.EndTime IS NEW.EndTime);
END;
""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Триггеры запрета пересечений принадлежат модулю Schedule и здесь не удаляются.
            migrationBuilder.Sql("""
DROP TRIGGER IF EXISTS trg_ScheduleSlots_BookingMatch_Update;
DROP TRIGGER IF EXISTS trg_ScheduleSlots_BookingMatch_Insert;
DROP TRIGGER IF EXISTS trg_ScheduleSlots_Classroom_Update;
DROP TRIGGER IF EXISTS trg_ScheduleSlots_Booking_Update;
""");

            migrationBuilder.Sql("""
CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_Booking_Update
BEFORE UPDATE OF BookingId ON ScheduleSlots
WHEN NEW.BookingId IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM Bookings WHERE Id = NEW.BookingId)
BEGIN SELECT RAISE(ABORT, 'FK_SLOT_BOOKING'); END;
""");
        }
    }
}
