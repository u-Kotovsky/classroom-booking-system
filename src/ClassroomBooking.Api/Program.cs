using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Bookings;
using ClassroomBooking.Classrooms;
using ClassroomBooking.Contracts;
using ClassroomBooking.Schedule;
using ClassroomBooking.Users;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLogging();

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ContractOperationExceptionFilter>();
});

builder.Services.AddOpenApi();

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
app.MapControllers();

app.Run();

public partial class Program;
