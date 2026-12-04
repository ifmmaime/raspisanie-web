using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Raspisanie.Api.Auth;

public static class AccountSetup
{
    public static void Apply(string connectionString, string studentPassword, string editorPassword, string owner)
    {
        if (owner is not ("student" or "editor")) throw new ArgumentException("Укажите владельца прежнего журнала: student или editor.");
        if (studentPassword.Length < 12 || editorPassword.Length < 12 || studentPassword == editorPassword)
            throw new ArgumentException("Задайте два разных пароля длиной от 12 символов.");

        using var connection = new NpgsqlConnection(connectionString);
        connection.Open();
        using var tx = connection.BeginTransaction();
        // Запуск миграции из двух терминалов не должен создать две пары пользователей.
        using var check = new NpgsqlCommand("""
            SELECT pg_advisory_xact_lock(hashtext(current_schema()), 45);
            """, connection, tx);
        check.ExecuteNonQuery();
        using var exists = new NpgsqlCommand("SELECT to_regclass(current_schema() || '.users') IS NOT NULL", connection, tx);
        if ((bool)exists.ExecuteScalar()!) return;

        using var resource = typeof(AccountSetup).Assembly.GetManifestResourceStream("Schedule.Accounts.sql")!;
        using var reader = new StreamReader(resource);
        using var command = new NpgsqlCommand(reader.ReadToEnd(), connection, tx);
        var hasher = new PasswordHasher<string>();
        command.Parameters.AddWithValue("student_hash", hasher.HashPassword("student", studentPassword));
        command.Parameters.AddWithValue("editor_hash", hasher.HashPassword("editor", editorPassword));
        command.Parameters.AddWithValue("owner", owner);
        command.ExecuteNonQuery();
        tx.Commit();
    }
}
