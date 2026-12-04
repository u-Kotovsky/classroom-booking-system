using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Bookings;
using ClassroomBooking.Bookings.Data;
using ClassroomBooking.Classrooms;
using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Contracts;
using ClassroomBooking.Schedule;
using ClassroomBooking.Schedule.Data;
using ClassroomBooking.Users;
using ClassroomBooking.Users.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLogging();

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ContractOperationExceptionFilter>();
});

builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("ClassroomBooking")
    ?? "Data Source=app.db;Default Timeout=30";

builder.Services.AddDbContextFactory<ClassroomsDbContext>(options =>
    options.UseSqlite(connectionString, sqlite => sqlite.MigrationsHistoryTable("__EFMigrationsHistory_Classrooms")));

builder.Services.AddDbContextFactory<UsersDbContext>(options =>
    options.UseSqlite(connectionString, sqlite => sqlite.MigrationsHistoryTable("__EFMigrationsHistory_Users")));

builder.Services.AddDbContextFactory<ScheduleDbContext>(options =>
    options.UseSqlite(connectionString, sqlite => sqlite.MigrationsHistoryTable("__EFMigrationsHistory_Schedule")));

builder.Services.AddDbContextFactory<BookingsDbContext>(options =>
    options.UseSqlite(connectionString, sqlite => sqlite.MigrationsHistoryTable("__EFMigrationsHistory_Bookings")));

builder.Services.AddSingleton<ScheduleService>();
builder.Services.AddSingleton<IScheduleConflictService>(sp => sp.GetRequiredService<ScheduleService>());
builder.Services.AddSingleton<IScheduleReservationService>(sp => sp.GetRequiredService<ScheduleService>());
builder.Services.AddSingleton<IScheduleReleaseService>(sp => sp.GetRequiredService<ScheduleService>());
builder.Services.AddSingleton<IScheduleQueryService>(sp => sp.GetRequiredService<ScheduleService>());

builder.Services.AddSingleton<IClassroomService, ClassroomService>();
builder.Services.AddSingleton<IUserService, UserService>();
builder.Services.AddSingleton<IBookingService, BookingService>();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();

await MigrateAsync<ClassroomsDbContext>(app.Services);
await MigrateAsync<UsersDbContext>(app.Services);
await MigrateAsync<ScheduleDbContext>(app.Services);
await MigrateAsync<BookingsDbContext>(app.Services);

app.MapOpenApi();
app.MapControllers();

app.Run();

static async Task MigrateAsync<TContext>(IServiceProvider services)
    where TContext : DbContext
{
    var factory = services.GetRequiredService<IDbContextFactory<TContext>>();
    await using var context = await factory.CreateDbContextAsync();
    await context.Database.MigrateAsync();
}

public partial class Program;
