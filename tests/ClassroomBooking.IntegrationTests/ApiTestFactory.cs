using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ClassroomBooking.IntegrationTests;

internal sealed class ApiTestFactory : WebApplicationFactory<Program>
{
    private readonly bool _useTestAuth;
    private readonly string _databasePath;
    private readonly bool _ownsDatabasePath;
    private readonly string _environment;
    private readonly string _keysPath;
    private readonly IReadOnlyDictionary<string, string?> _settings;

    public ApiTestFactory() : this(databasePath: null) { }

    public ApiTestFactory(bool useTestAuth) : this(databasePath: null, useTestAuth: useTestAuth) { }

    public ApiTestFactory(
        string? databasePath,
        bool useTestAuth = true,
        string environment = "Development",
        IReadOnlyDictionary<string, string?>? settings = null)
    {
        _useTestAuth = useTestAuth;
        _ownsDatabasePath = databasePath is null;
        _databasePath = databasePath
            ?? Path.Combine(Path.GetTempPath(), $"classroom-booking-test-{Guid.NewGuid():N}.db");
        _environment = environment;
        _keysPath = Path.Combine(Path.GetTempPath(), $"cb-keys-{Guid.NewGuid():N}");
        _settings = settings ?? new Dictionary<string, string?>();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        builder.UseSetting("ConnectionStrings:ClassroomBooking", $"Data Source={_databasePath};Pooling=False");
        builder.UseSetting("DataProtection:KeysPath", _keysPath);
        foreach (var pair in _settings)
        {
            builder.UseSetting(pair.Key, pair.Value);
        }
        if (!_useTestAuth)
        {
            return;
        }
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                options.DefaultScheme = TestAuthHandler.SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                TestAuthHandler.SchemeName, _ => { });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
        {
            return;
        }
        if (Directory.Exists(_keysPath))
        {
            Directory.Delete(_keysPath, recursive: true);
        }
        if (!_ownsDatabasePath)
        {
            return;
        }
        foreach (var suffix in new[] { string.Empty, "-journal", "-wal", "-shm" })
        {
            var path = _databasePath + suffix;
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
