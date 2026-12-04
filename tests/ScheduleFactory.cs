using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace Raspisanie.Tests;

// У каждого теста своя схема. В ней выполняются те же SQL-скрипты, что при запуске приложения.
public sealed class ScheduleFactory : WebApplicationFactory<Program>
{
    private readonly string server = Environment.GetEnvironmentVariable("SCHEDULE_TEST_DB")
        ?? throw new InvalidOperationException("Задайте SCHEDULE_TEST_DB для интеграционных тестов.");
    private readonly string schema = "test_" + Guid.NewGuid().ToString("N");
    public string ConnectionString => new NpgsqlConnectionStringBuilder(server) { SearchPath = schema }.ToString();

    public ScheduleFactory()
    {
        using var root = new NpgsqlConnection(server);
        root.Open();
        using var create = new NpgsqlCommand($"CREATE SCHEMA {schema}", root);
        create.ExecuteNonQuery();
        using var connection = new NpgsqlConnection(ConnectionString);
        connection.Open();
        foreach (var script in new[] { "02_schema.sql", "03_demo.sql" })
        {
            var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "db", script));
            using var command = new NpgsqlCommand(sql, connection);
            command.ExecuteNonQuery();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Schedule", ConnectionString);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        using var connection = new NpgsqlConnection(server);
        connection.Open();
        using var command = new NpgsqlCommand($"DROP SCHEMA IF EXISTS {schema} CASCADE", connection);
        command.ExecuteNonQuery();
    }
}
