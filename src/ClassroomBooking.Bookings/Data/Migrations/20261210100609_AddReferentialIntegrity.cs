using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassroomBooking.Bookings.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReferentialIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.Sql("""
    CREATE TRIGGER IF NOT EXISTS trg_Bookings_User_Insert
    BEFORE INSERT ON Bookings
    WHEN NOT EXISTS (SELECT 1 FROM Users WHERE Id = NEW.UserId)
    BEGIN SELECT RAISE(ABORT, 'FK_BOOKING_USER'); END;

    CREATE TRIGGER IF NOT EXISTS trg_Bookings_Classroom_Insert
    BEFORE INSERT ON Bookings
    WHEN NOT EXISTS (SELECT 1 FROM Classrooms WHERE Id = NEW.ClassroomId)
    BEGIN SELECT RAISE(ABORT, 'FK_BOOKING_CLASSROOM'); END;

    CREATE TRIGGER IF NOT EXISTS trg_Bookings_Refs_Update
    BEFORE UPDATE OF UserId, ClassroomId ON Bookings
    WHEN NOT EXISTS (SELECT 1 FROM Users WHERE Id = NEW.UserId)
      OR NOT EXISTS (SELECT 1 FROM Classrooms WHERE Id = NEW.ClassroomId)
    BEGIN SELECT RAISE(ABORT, 'FK_BOOKING_REFS'); END;

    CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_Classroom_Insert
    BEFORE INSERT ON ScheduleSlots
    WHEN NOT EXISTS (SELECT 1 FROM Classrooms WHERE Id = NEW.ClassroomId)
    BEGIN SELECT RAISE(ABORT, 'FK_SLOT_CLASSROOM'); END;

    CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_Booking_Insert
    BEFORE INSERT ON ScheduleSlots
    WHEN NEW.BookingId IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM Bookings WHERE Id = NEW.BookingId)
    BEGIN SELECT RAISE(ABORT, 'FK_SLOT_BOOKING'); END;

    CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_Booking_Update
    BEFORE UPDATE OF BookingId ON ScheduleSlots
    WHEN NEW.BookingId IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM Bookings WHERE Id = NEW.BookingId)
    BEGIN SELECT RAISE(ABORT, 'FK_SLOT_BOOKING'); END;

    CREATE TRIGGER IF NOT EXISTS trg_Users_Delete_Guard
    BEFORE DELETE ON Users
    WHEN EXISTS (SELECT 1 FROM Bookings WHERE UserId = OLD.Id)
    BEGIN SELECT RAISE(ABORT, 'FK_USER_IN_USE'); END;

    CREATE TRIGGER IF NOT EXISTS trg_Classrooms_Delete_Guard
    BEFORE DELETE ON Classrooms
    WHEN EXISTS (SELECT 1 FROM Bookings WHERE ClassroomId = OLD.Id)
      OR EXISTS (SELECT 1 FROM ScheduleSlots WHERE ClassroomId = OLD.Id)
    BEGIN SELECT RAISE(ABORT, 'FK_CLASSROOM_IN_USE'); END;

    CREATE TRIGGER IF NOT EXISTS trg_Bookings_Delete_Guard
    BEFORE DELETE ON Bookings
    WHEN EXISTS (SELECT 1 FROM ScheduleSlots WHERE BookingId = OLD.Id)
    BEGIN SELECT RAISE(ABORT, 'FK_BOOKING_IN_USE'); END;
    """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
DROP TRIGGER IF EXISTS trg_Bookings_Delete_Guard;
DROP TRIGGER IF EXISTS trg_Classrooms_Delete_Guard;
DROP TRIGGER IF EXISTS trg_Users_Delete_Guard;
DROP TRIGGER IF EXISTS trg_ScheduleSlots_Booking_Update;
DROP TRIGGER IF EXISTS trg_ScheduleSlots_Booking_Insert;
DROP TRIGGER IF EXISTS trg_ScheduleSlots_Classroom_Insert;
DROP TRIGGER IF EXISTS trg_Bookings_Refs_Update;
DROP TRIGGER IF EXISTS trg_Bookings_Classroom_Insert;
DROP TRIGGER IF EXISTS trg_Bookings_User_Insert;
""");
        }
    }
}
