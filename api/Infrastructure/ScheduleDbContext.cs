using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Raspisanie.Api.Infrastructure;

public sealed class ScheduleDbContext(DbContextOptions<ScheduleDbContext> options) : DbContext(options)
{
    public DbSet<LessonRow> Lessons => Set<LessonRow>();
    public DbSet<LessonView> Details => Set<LessonView>();
    public DbSet<AttendanceRow> Attendance => Set<AttendanceRow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<LessonRow>().ToTable("lessons").HasKey(x => x.Id);
        model.Entity<LessonView>().HasNoKey().ToView("lesson_details");
        model.Entity<AttendanceRow>().ToTable("attendance").HasKey(x => x.LessonId);
        foreach (var type in model.Model.GetEntityTypes())
            foreach (var property in type.GetProperties())
                property.SetColumnName(JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
    }
}

public sealed class LessonRow
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int SubjectId { get; set; }
    public int TeacherId { get; set; }
    public int RoomId { get; set; }
}

public sealed class LessonView
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public required string SearchSubject { get; set; }
    public required string Subject { get; set; }
    public required string Teacher { get; set; }
    public required string Room { get; set; }
}

public sealed class AttendanceRow
{
    public int LessonId { get; set; }
    public bool IsPresent { get; set; }
}
