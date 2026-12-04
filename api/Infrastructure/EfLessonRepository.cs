using Raspisanie.Api.Auth;
using Microsoft.EntityFrameworkCore;
using Raspisanie.Api.Domain;

namespace Raspisanie.Api.Infrastructure;

public sealed class EfLessonRepository(ScheduleDbContext db, CurrentUser user) : ILessonRepository
{
    private sealed class Entry
    {
        public required LessonView Details { get; init; }
        public bool? Mark { get; init; }

        public Lesson ToLesson() => new(Details.Id, new LessonDetails(Details.Date, Details.StartTime,
            Details.EndTime, Details.Subject, Details.Teacher, Details.Room), Mark);
    }

    private IQueryable<Entry> Entries =>
        from lesson in db.Details
        join mark in db.Attendance.Where(m => m.UserId == user.Id) on lesson.Id equals mark.LessonId into marks
        from mark in marks.DefaultIfEmpty()
        select new Entry { Details = lesson, Mark = (bool?)mark.IsPresent };

    public IReadOnlyList<Lesson> GetAll() => Entries.AsEnumerable().Select(e => e.ToLesson()).ToArray();

    public IReadOnlyList<Lesson> List(DateOnly? date, string? search, string? attendance, int page, int pageSize, out int total)
    {
        var query = Entries;
        if (date.HasValue) query = query.Where(e => e.Details.Date == date);
        if (!string.IsNullOrEmpty(search))
        {
            var escaped = search.ToLowerInvariant().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            query = query.Where(e => EF.Functions.Like(e.Details.SearchSubject, $"%{escaped}%", "\\"));
        }
        query = attendance switch
        {
            "present" => query.Where(e => e.Mark == true),
            "absent" => query.Where(e => e.Mark == false),
            "unmarked" => query.Where(e => e.Mark == null),
            _ => query
        };
        total = query.Count();
        var offset = (long)(page - 1) * pageSize;
        if (offset >= total) return [];
        return query.OrderBy(e => e.Details.Date).ThenBy(e => e.Details.StartTime).ThenBy(e => e.Details.Id)
            .Skip((int)offset).Take(pageSize).AsEnumerable().Select(e => e.ToLesson()).ToArray();
    }

    public Lesson? Find(int id) => Entries.SingleOrDefault(e => e.Details.Id == id)?.ToLesson();

    public IReadOnlyList<Lesson> AddRange(IReadOnlyList<LessonDetails> details)
    {
        using var transaction = db.Database.BeginTransaction();
        var rows = new List<LessonRow>();
        foreach (var item in details)
        {
            var row = new LessonRow();
            SetDetails(row, item);
            db.Lessons.Add(row);
            rows.Add(row);
        }
        db.SaveChanges();
        transaction.Commit();
        return rows.Select((row, i) => new Lesson(row.Id, details[i])).ToArray();
    }

    public bool Update(int id, LessonDetails details)
    {
        using var transaction = db.Database.BeginTransaction();
        var row = db.Lessons.Find(id);
        if (row is null) return false;
        SetDetails(row, details);
        try { db.SaveChanges(); }
        catch (DbUpdateConcurrencyException) { return false; }
        transaction.Commit();
        return true;
    }

    public bool Delete(int id) => db.Lessons.Where(row => row.Id == id).ExecuteDelete() == 1;

    private void SetDetails(LessonRow row, LessonDetails details)
    {
        row.Date = details.Date;
        row.StartTime = details.StartTime;
        row.EndTime = details.EndTime;
        row.SubjectId = LookupId($"INSERT INTO subjects(name) VALUES ({details.Subject}) ON CONFLICT(name) DO UPDATE SET name=EXCLUDED.name RETURNING id");
        row.TeacherId = LookupId($"INSERT INTO teachers(name) VALUES ({details.Teacher}) ON CONFLICT(name) DO UPDATE SET name=EXCLUDED.name RETURNING id");
        row.RoomId = LookupId($"INSERT INTO rooms(name) VALUES ({details.Room}) ON CONFLICT(name) DO UPDATE SET name=EXCLUDED.name RETURNING id");
    }

    private int LookupId(FormattableString command) => db.Database.SqlQuery<int>(command).AsEnumerable().Single();
}
