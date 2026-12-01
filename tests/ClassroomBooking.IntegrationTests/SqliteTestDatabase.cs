using Microsoft.EntityFrameworkCore;

namespace ClassroomBooking.IntegrationTests;

internal sealed class SqliteTestDatabase<TContext> : IDisposable
    where TContext : DbContext
{
    private readonly string _databasePath;

    private SqliteTestDatabase(string databasePath, IDbContextFactory<TContext> factory)
    {
        _databasePath = databasePath;
        Factory = factory;
    }

    public IDbContextFactory<TContext> Factory { get; }

    public static SqliteTestDatabase<TContext> Create(Func<DbContextOptions<TContext>, TContext> creator)
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"cb-test-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<TContext>()
            .UseSqlite($"Data Source={databasePath};Pooling=False")
            .Options;

        using (var context = creator(options))
        {
            context.Database.Migrate();
        }

        return new SqliteTestDatabase<TContext>(databasePath, new SharedConnectionFactory(options, creator));
    }

    public void Dispose()
    {
        foreach (var suffix in new[] { string.Empty, "-journal", "-wal", "-shm" })
        {
            var path = _databasePath + suffix;

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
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
