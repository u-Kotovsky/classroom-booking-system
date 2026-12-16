using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ClassroomBooking.IntegrationTests;

internal sealed class ApiTestFactory : WebApplicationFactory<Program>
{
    private readonly bool _useTestAuth;
    private readonly string _databaseName;
    private readonly bool _ownsDatabase;
    private readonly string _environment;
    private readonly string _keysPath;
    private readonly IReadOnlyDictionary<string, string?> _settings;

    public ApiTestFactory() : this(databaseName: null) { }
    public ApiTestFactory(bool useTestAuth) : this(databaseName: null, useTestAuth: useTestAuth) { }
    public ApiTestFactory(string? databaseName, bool useTestAuth = true, string environment = "Development", IReadOnlyDictionary<string, string?>? settings = null)
    {
        _useTestAuth = useTestAuth;
        _ownsDatabase = databaseName is null;
        _databaseName = databaseName ?? $"cb_api_{Guid.NewGuid():N}";
        if (_ownsDatabase) PostgresTestServer.CreateDatabase(_databaseName);
        _environment = environment;
        _keysPath = Path.Combine(Path.GetTempPath(), $"cb-keys-{Guid.NewGuid():N}");
        _settings = settings ?? new Dictionary<string, string?>();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        var cs = $"{PostgresTestServer.BaseConnectionString};Database={_databaseName}";
        builder.UseSetting("ConnectionStrings:ClassroomBooking", cs);
        builder.UseSetting("DataProtection:KeysPath", _keysPath);
        foreach (var pair in _settings) builder.UseSetting(pair.Key, pair.Value);

        if (!_useTestAuth) return;
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options => { options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName; options.DefaultChallengeScheme = TestAuthHandler.SchemeName; options.DefaultScheme = TestAuthHandler.SchemeName; })
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        if (Directory.Exists(_keysPath)) Directory.Delete(_keysPath, true);
        if (_ownsDatabase) PostgresTestServer.DropDatabase(_databaseName);
    }
}
