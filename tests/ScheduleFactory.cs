using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Raspisanie.Api.Auth;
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

    private readonly string studentPassword = Guid.NewGuid().ToString("N");
    private readonly string editorPassword = Guid.NewGuid().ToString("N");
    private readonly string jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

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
        AccountSetup.Apply(ConnectionString, studentPassword, editorPassword, "editor");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Schedule", ConnectionString).UseSetting("Auth:Key", jwtKey);

    public string ExpiredToken()
    {
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(Convert.FromBase64String(jwtKey));
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(JwtSettings.Issuer, JwtSettings.Audience,
            [new System.Security.Claims.Claim("sub", "1"), new System.Security.Claims.Claim("role", "student")],
            notBefore: DateTime.UtcNow.AddMinutes(-30), expires: DateTime.UtcNow.AddMinutes(-10),
            signingCredentials: new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256));
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<HttpClient> Login(string login)
    {
        var client = CreateClient();
        var password = login == "editor" ? editorPassword : studentPassword;
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { login, password });
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("token").GetString());
        return client;
    }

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
