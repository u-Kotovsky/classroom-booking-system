using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassroomBooking.Schedule.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduleOverlapGuard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_NoOverlap_Insert
AFTER INSERT ON ScheduleSlots
WHEN NEW.Status <> 'Free'
BEGIN
    SELECT RAISE(ABORT, 'SCHEDULE_OVERLAP')
    WHERE EXISTS (
        SELECT 1
        FROM ScheduleSlots AS s
        WHERE s.Id <> NEW.Id
          AND s.ClassroomId = NEW.ClassroomId
          AND s.Status <> 'Free'
          AND s.StartTime < NEW.EndTime
          AND NEW.StartTime < s.EndTime
    );
END;
""");

            migrationBuilder.Sql("""
CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_NoOverlap_Update
AFTER UPDATE ON ScheduleSlots
WHEN NEW.Status <> 'Free'
BEGIN
    SELECT RAISE(ABORT, 'SCHEDULE_OVERLAP')
    WHERE EXISTS (
        SELECT 1
        FROM ScheduleSlots AS s
        WHERE s.Id <> NEW.Id
          AND s.ClassroomId = NEW.ClassroomId
          AND s.Status <> 'Free'
          AND s.StartTime < NEW.EndTime
          AND NEW.StartTime < s.EndTime
    );
END;
""");
            migrationBuilder.Sql("""
    CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_NoOverlap_Insert
    AFTER INSERT ON ScheduleSlots
    WHEN NEW.Status <> 'Free'
    BEGIN
        SELECT RAISE(ABORT, 'SCHEDULE_OVERLAP')
        WHERE EXISTS (
            SELECT 1 FROM ScheduleSlots AS s
            WHERE s.Id <> NEW.Id
              AND s.ClassroomId = NEW.ClassroomId
              AND s.Status <> 'Free'
              AND s.StartTime < NEW.EndTime
              AND NEW.StartTime < s.EndTime
        );
    END;
    """);

            migrationBuilder.Sql("""
    CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_NoOverlap_Update
    AFTER UPDATE ON ScheduleSlots
    WHEN NEW.Status <> 'Free'
    BEGIN
        SELECT RAISE(ABORT, 'SCHEDULE_OVERLAP')
        WHERE EXISTS (
            SELECT 1 FROM ScheduleSlots AS s
            WHERE s.Id <> NEW.Id
              AND s.ClassroomId = NEW.ClassroomId
              AND s.Status <> 'Free'
              AND s.StartTime < NEW.EndTime
              AND NEW.StartTime < s.EndTime
        );
    END;
    """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
    CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_NoOverlap_Insert
    AFTER INSERT ON ScheduleSlots
    WHEN NEW.Status <> 'Free'
    BEGIN
        SELECT RAISE(ABORT, 'SCHEDULE_OVERLAP')
        WHERE EXISTS (
            SELECT 1 FROM ScheduleSlots AS s
            WHERE s.Id <> NEW.Id
              AND s.ClassroomId = NEW.ClassroomId
              AND s.Status <> 'Free'
              AND s.StartTime < NEW.EndTime
              AND NEW.StartTime < s.EndTime
        );
    END;
    """);

            migrationBuilder.Sql("""
    CREATE TRIGGER IF NOT EXISTS trg_ScheduleSlots_NoOverlap_Update
    AFTER UPDATE ON ScheduleSlots
    WHEN NEW.Status <> 'Free'
    BEGIN
        SELECT RAISE(ABORT, 'SCHEDULE_OVERLAP')
        WHERE EXISTS (
            SELECT 1 FROM ScheduleSlots AS s
            WHERE s.Id <> NEW.Id
              AND s.ClassroomId = NEW.ClassroomId
              AND s.Status <> 'Free'
              AND s.StartTime < NEW.EndTime
              AND NEW.StartTime < s.EndTime
        );
    END;
    """);
        }
    }
}
