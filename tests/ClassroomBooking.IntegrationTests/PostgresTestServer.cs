using Npgsql;

namespace ClassroomBooking.IntegrationTests;

internal static class PostgresTestServer
{
    public static string BaseConnectionString { get; } =
        Environment.GetEnvironmentVariable("CLASSROOMBOOKING_TEST_PG")
        ?? "Host=localhost;Port=5432;Username=booking;Password=dev";

    public static void CreateDatabase(string name) => Execute($"CREATE DATABASE \"{name}\"");

    public static void DropDatabase(string name) =>
        Execute($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");

    private static void Execute(string sql)
    {
        using var connection = new NpgsqlConnection($"{BaseConnectionString};Database=postgres");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
