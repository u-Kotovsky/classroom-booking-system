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

    public ApiTestFactory() : this(databasePath: null, useTestAuth: true) { }

    public ApiTestFactory(bool useTestAuth) : this(databasePath: null, useTestAuth: useTestAuth) { }

    public ApiTestFactory(string? databasePath, bool useTestAuth = true)
    {
        _useTestAuth = useTestAuth;
        _ownsDatabasePath = databasePath is null;
        _databasePath = databasePath
            ?? Path.Combine(Path.GetTempPath(), $"classroom-booking-test-{Guid.NewGuid():N}.db");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:ClassroomBooking", $"Data Source={_databasePath};Pooling=False");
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
        if (!disposing || !_ownsDatabasePath)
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
