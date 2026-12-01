using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Bookings;
using ClassroomBooking.Classrooms;
using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Contracts;
using ClassroomBooking.Schedule;
using ClassroomBooking.Users;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLogging();

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ContractOperationExceptionFilter>();
});

builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("ClassroomBooking")
    ?? "Data Source=app.db";

builder.Services.AddDbContextFactory<ClassroomsDbContext>(options =>
    options.UseSqlite(
        connectionString,
        sqlite => sqlite.MigrationsHistoryTable("__EFMigrationsHistory_Classrooms")));

builder.Services.AddSingleton<ScheduleService>();
builder.Services.AddSingleton<IScheduleConflictService>(sp => sp.GetRequiredService<ScheduleService>());
builder.Services.AddSingleton<IScheduleReservationService>(sp => sp.GetRequiredService<ScheduleService>());
builder.Services.AddSingleton<IScheduleReleaseService>(sp => sp.GetRequiredService<ScheduleService>());
builder.Services.AddSingleton<IScheduleQueryService>(sp => sp.GetRequiredService<ScheduleService>());

builder.Services.AddSingleton<IClassroomService, ClassroomService>();
builder.Services.AddSingleton<IUserService, UserService>();
builder.Services.AddSingleton<IBookingService, BookingService>();

var app = builder.Build();

app.MapOpenApi();

var classroomFactory = app.Services.GetRequiredService<IDbContextFactory<ClassroomsDbContext>>();
await using (var classroomContext = await classroomFactory.CreateDbContextAsync())
{
    await classroomContext.Database.MigrateAsync();
}

app.MapControllers();

app.Run();

public partial class Program;
