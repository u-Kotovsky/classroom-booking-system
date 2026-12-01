using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClassroomBooking.IntegrationTests;

internal sealed class SqliteTestDatabase<TContext> : IDisposable
    where TContext : DbContext
{
    private readonly SqliteConnection _connection;

    private SqliteTestDatabase(SqliteConnection connection, IDbContextFactory<TContext> factory)
    {
        _connection = connection;
        Factory = factory;
    }

    public IDbContextFactory<TContext> Factory { get; }

    public static SqliteTestDatabase<TContext> Create(Func<DbContextOptions<TContext>, TContext> creator)
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<TContext>()
            .UseSqlite(connection)
            .Options;

        using (var context = creator(options))
        {
            context.Database.Migrate();
        }

        return new SqliteTestDatabase<TContext>(connection, new SharedConnectionFactory(options, creator));
    }

    public void Dispose()
    {
        _connection.Dispose();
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
