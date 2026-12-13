using System.Net;
using System.Threading.RateLimiting;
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
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLogging();
var forwardedEnabled = builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled");
if (forwardedEnabled)
{
    var proxyValues = (builder.Configuration["ForwardedHeaders:KnownProxies"] ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    if (proxyValues.Length == 0)
    {
        throw new InvalidOperationException(
            "КРИТИЧЕСКАЯ ОШИБКА: ForwardedHeaders:Enabled=true требует ForwardedHeaders:KnownProxies " +
            "(IP-адрес reverse proxy). Иначе заголовки X-Forwarded-* не проверяются.");
    }
    var trustedProxies = proxyValues.Select(IPAddress.Parse).ToArray();
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownProxies.Clear();
        options.KnownNetworks.Clear();
        foreach (var proxy in trustedProxies)
        {
            options.KnownProxies.Add(proxy);
        }
    });
}
builder.Services.AddControllers(options =>
{
    options.Filters.Add<ContractOperationExceptionFilter>();
});
builder.Services.AddRazorPages();
var orgTimeZoneId = builder.Configuration["Organization:TimeZoneId"] ?? "Europe/Moscow";
builder.Services.AddSingleton(new OrganizationTime(orgTimeZoneId));
builder.Services.AddOpenApi();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.Events = new CookieAuthenticationEvents
        {
            OnRedirectToLogin = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api"))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                }
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api"))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                }
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();

var keysPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "keys");
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
    .SetApplicationName("ClassroomBooking");

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            $"{context.Request.Method}:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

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
builder.Services.AddSingleton<IScheduleBlockService>(sp => sp.GetRequiredService<ScheduleService>());

builder.Services.AddSingleton<IClassroomService, ClassroomService>();
builder.Services.AddSingleton<IPasswordHasher<UserEntity>, PasswordHasher<UserEntity>>();
builder.Services.AddSingleton<UserService>();
builder.Services.AddSingleton<IUserService>(sp => sp.GetRequiredService<UserService>());
builder.Services.AddSingleton<IAuthService>(sp => sp.GetRequiredService<UserService>());
builder.Services.AddSingleton<IBookingService, BookingService>();


var app = builder.Build();

if (forwardedEnabled)
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<CorrelationIdMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

EnsureWritableDirectory(keysPath, "ключей Data Protection");
var databaseDirectory = Path.GetDirectoryName(
    Path.GetFullPath(new SqliteConnectionStringBuilder(connectionString).DataSource))
    ?? app.Environment.ContentRootPath;
EnsureWritableDirectory(databaseDirectory, "базы данных");

await MigrateAsync<ClassroomsDbContext>(app.Services);
await MigrateAsync<UsersDbContext>(app.Services);
await MigrateAsync<ScheduleDbContext>(app.Services);
await MigrateAsync<BookingsDbContext>(app.Services);

await UpgradeClassroomDataAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    await SeedDefaultPasswordsAsync(app.Services);
}
else
{
    await SeedAdminPasswordAsync(app.Services, app.Configuration);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapControllers();
app.MapRazorPages();
app.MapGet("/healthz", async (
    IDbContextFactory<ClassroomsDbContext> factory,
    CancellationToken cancellationToken) =>
{
    await using var context = await factory.CreateDbContextAsync(cancellationToken);
    return await context.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok("ok")
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

app.Run();

static async Task MigrateAsync<TContext>(IServiceProvider services)
    where TContext : DbContext
{
    var factory = services.GetRequiredService<IDbContextFactory<TContext>>();
    await using var context = await factory.CreateDbContextAsync();
    await context.Database.MigrateAsync();
}

static async Task SeedDefaultPasswordsAsync(IServiceProvider services)
{
    var defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["admin@edu.local"] = "Admin123!",
        ["ivanov@edu.local"] = "Teacher123!",
        ["petrov@edu.local"] = "Student123!"
    };
    var factory = services.GetRequiredService<IDbContextFactory<UsersDbContext>>();
    var hasher = services.GetRequiredService<IPasswordHasher<UserEntity>>();
    await using var context = await factory.CreateDbContextAsync();
    var users = await context.Users.ToListAsync();
    foreach (var user in users)
    {
        if (string.IsNullOrEmpty(user.PasswordHash) && defaults.TryGetValue(user.Email, out var password))
        {
            user.PasswordHash = hasher.HashPassword(user, password);
        }
    }
    await context.SaveChangesAsync();
}

static async Task SeedAdminPasswordAsync(IServiceProvider services, IConfiguration configuration)
{
    var password = configuration["Bootstrap:AdminPassword"];
    var logger = services.GetRequiredService<ILogger<Program>>();

    if (string.IsNullOrEmpty(password))
    {
        var message = "КРИТИЧЕСКАЯ ОШИБКА: Переменная окружения Bootstrap__AdminPassword не задана. " +
                      "В режиме Production первоначальный пароль администратора обязателен. " +
                      "Задайте её в .env файле или окружении контейнера и перезапустите приложение.";
        logger.LogError(message);
        throw new InvalidOperationException(message);
    }

    if (password.Length < 8)
    {
        var message = "КРИТИЧЕСКАЯ ОШИБКА: Пароль администратора (Bootstrap__AdminPassword) должен быть не короче 8 символов.";
        logger.LogError(message);
        throw new InvalidOperationException(message);
    }

    var factory = services.GetRequiredService<IDbContextFactory<UsersDbContext>>();
    var hasher = services.GetRequiredService<IPasswordHasher<UserEntity>>();
    await using var context = await factory.CreateDbContextAsync();
    var admin = await context.Users.FirstOrDefaultAsync(user => user.Email == "admin@edu.local");

    if (admin is not null && string.IsNullOrEmpty(admin.PasswordHash))
    {
        admin.PasswordHash = hasher.HashPassword(admin, password);
        await context.SaveChangesAsync();
        logger.LogInformation("Первоначальный пароль администратора успешно установлен.");
    }
}

static async Task UpgradeClassroomDataAsync(IServiceProvider services)
{
    var factory = services.GetRequiredService<IDbContextFactory<ClassroomsDbContext>>();
    var logger = services.GetRequiredService<ILogger<Program>>();
    await using var context = await factory.CreateDbContextAsync();
    var classrooms = await context.Classrooms.ToListAsync();
    var changed = false;

    foreach (var classroom in classrooms)
    {
        var nameKey = ClassroomNameNormalizer.ToKey(classroom.Name);
        var buildingKey = ClassroomNameNormalizer.ToKey(classroom.Building);
        if (classroom.NameKey != nameKey || classroom.BuildingKey != buildingKey)
        {
            classroom.NameKey = nameKey;
            classroom.BuildingKey = buildingKey;
            changed = true;
        }
        if (classroom.Status == "Reserved")
        {
            classroom.Status = ClassroomStatuses.Available;
            changed = true;
            logger.LogWarning(
                "Legacy classroom status converted: ClassroomId={ClassroomId} Reserved -> Available",
                classroom.Id);
        }
    }

    var duplicates = classrooms
        .GroupBy(item => (item.BuildingKey, item.NameKey))
        .Where(group => group.Count() > 1)
        .Select(group => $"{group.Key.BuildingKey} / {group.Key.NameKey}")
        .ToList();
    if (duplicates.Count > 0)
    {
        var message =
            "КРИТИЧЕСКАЯ ОШИБКА: каталог содержит дубли аудиторий (здание / название): " +
            string.Join("; ", duplicates) +
            ". Переименуйте или объедините дубли и перезапустите приложение.";
        logger.LogError(message);
        throw new InvalidOperationException(message);
    }

    if (changed)
    {
        await context.SaveChangesAsync();
        logger.LogInformation("Classroom reference data upgraded.");
    }
}

static void EnsureWritableDirectory(string path, string purpose)
{
    try
    {
        Directory.CreateDirectory(path);
        var probe = Path.Combine(path, $".probe-{Guid.NewGuid():N}");
        File.WriteAllText(probe, "ok");
        File.Delete(probe);
    }
    catch (Exception exception)
    {
        throw new InvalidOperationException(
            $"КРИТИЧЕСКАЯ ОШИБКА: каталог {purpose} '{path}' недоступен для записи. " +
            "Приложение работает от непривилегированного пользователя UID 1654; " +
            "проверьте владельца и права тома.", exception);
    }
}

public partial class Program;
