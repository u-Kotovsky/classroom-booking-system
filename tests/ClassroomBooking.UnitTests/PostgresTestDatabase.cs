using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClassroomBooking.UnitTests;

internal sealed class PostgresTestDatabase<TContext> : IDisposable
    where TContext : DbContext
{
    private readonly string _databaseName;

    private PostgresTestDatabase(string databaseName, IDbContextFactory<TContext> factory)
    {
        _databaseName = databaseName;
        Factory = factory;
    }

    public IDbContextFactory<TContext> Factory { get; }

    public static PostgresTestDatabase<TContext> Create(Func<DbContextOptions<TContext>, TContext> creator)
    {
        var databaseName = $"cb_unit_{Guid.NewGuid():N}";
        PostgresTestServer.CreateDatabase(databaseName);
        var options = new DbContextOptionsBuilder<TContext>()
            .UseNpgsql($"{PostgresTestServer.BaseConnectionString};Database={databaseName}")
            .Options;
        using (var context = creator(options))
        {
            context.Database.Migrate();
        }
        return new PostgresTestDatabase<TContext>(databaseName, new SharedConnectionFactory(options, creator));
    }

    public void Dispose()
    {
        PostgresTestServer.DropDatabase(_databaseName);
    }

    private sealed class SharedConnectionFactory : IDbContextFactory<TContext>
    {
        private readonly DbContextOptions<TContext> _options;
        private readonly Func<DbContextOptions<TContext>, TContext> _creator;

        public SharedConnectionFactory(
            DbContextOptions<TContext> options,
            Func<DbContextOptions<TContext>, TContext> creator)
        {
            _options = options;
            _creator = creator;
        }

        public TContext CreateDbContext() => _creator(_options);
    }
}
