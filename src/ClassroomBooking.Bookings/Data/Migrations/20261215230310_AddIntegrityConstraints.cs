using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassroomBooking.Bookings.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIntegrityConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        ALTER TABLE "Bookings"
            ADD CONSTRAINT "FK_Bookings_Users"
                FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
            ADD CONSTRAINT "FK_Bookings_Classrooms"
                FOREIGN KEY ("ClassroomId") REFERENCES "Classrooms" ("Id") ON DELETE RESTRICT;

        ALTER TABLE "ScheduleSlots"
            ADD CONSTRAINT "FK_ScheduleSlots_Classrooms"
                FOREIGN KEY ("ClassroomId") REFERENCES "Classrooms" ("Id") ON DELETE RESTRICT,
            ADD CONSTRAINT "FK_ScheduleSlots_Bookings"
                FOREIGN KEY ("BookingId") REFERENCES "Bookings" ("Id") ON DELETE RESTRICT;

        CREATE FUNCTION check_slot_booking_match() RETURNS trigger AS $$
        DECLARE b RECORD;
        BEGIN
            IF NEW."BookingId" IS NOT NULL THEN
                SELECT "ClassroomId", "StartTime", "EndTime" INTO b
                FROM "Bookings" WHERE "Id" = NEW."BookingId";
                IF FOUND AND (b."ClassroomId" <> NEW."ClassroomId"
                           OR b."StartTime" <> NEW."StartTime"
                           OR b."EndTime" <> NEW."EndTime") THEN
                    RAISE EXCEPTION 'SLOT_BOOKING_MISMATCH';
                END IF;
            END IF;
            RETURN NEW;
        END $$ LANGUAGE plpgsql;

        CREATE TRIGGER "TR_ScheduleSlots_BookingMatch"
        BEFORE INSERT OR UPDATE OF "BookingId", "ClassroomId", "StartTime", "EndTime"
        ON "ScheduleSlots"
        FOR EACH ROW EXECUTE FUNCTION check_slot_booking_match();
        """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        DROP TRIGGER IF EXISTS "TR_ScheduleSlots_BookingMatch" ON "ScheduleSlots";
        DROP FUNCTION IF EXISTS check_slot_booking_match();
        ALTER TABLE "ScheduleSlots"
            DROP CONSTRAINT IF EXISTS "FK_ScheduleSlots_Bookings",
            DROP CONSTRAINT IF EXISTS "FK_ScheduleSlots_Classrooms";
        ALTER TABLE "Bookings"
            DROP CONSTRAINT IF EXISTS "FK_Bookings_Classrooms",
            DROP CONSTRAINT IF EXISTS "FK_Bookings_Users";
        """);
        }
    }
}
