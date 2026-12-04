using Microsoft.EntityFrameworkCore;
using Npgsql;
using Raspisanie.Api.Domain;

namespace Raspisanie.Api.Infrastructure;

public sealed class SqlAttendanceRepository(ScheduleDbContext db) : IAttendanceRepository
{
    public bool Mark(int lessonId, bool? isPresent)
    {
        using var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        connection.Open();
        using var transaction = connection.BeginTransaction();
        // Блокировка сохраняет занятие до конца изменения отметки.
        using var find = new NpgsqlCommand("SELECT id FROM lessons WHERE id = @id FOR KEY SHARE", connection, transaction);
        find.Parameters.AddWithValue("id", lessonId);
        if (find.ExecuteScalar() is null) return false;

        var sql = isPresent.HasValue
            ? """
              INSERT INTO attendance(lesson_id, is_present) VALUES (@id, @present)
              ON CONFLICT (lesson_id) DO UPDATE SET is_present = EXCLUDED.is_present
              """
            : "DELETE FROM attendance WHERE lesson_id = @id";
        using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("id", lessonId);
        if (isPresent.HasValue) command.Parameters.AddWithValue("present", isPresent.Value);
        command.ExecuteNonQuery();
        transaction.Commit();
        return true;
    }
}
