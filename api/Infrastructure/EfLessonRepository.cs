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

    // Фильтруем отметки до LEFT JOIN, чтобы видеть и занятия, отмеченные только другими людьми.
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
            var term = search.ToLowerInvariant();
            query = query.Where(entry => entry.Details.SearchSubject.Contains(term));
        }
        query = attendance switch
        {
            "present" => query.Where(e => e.Mark == true),
            "absent" => query.Where(e => e.Mark == false),
            "unmarked" => query.Where(e => e.Mark == null),
            _ => query
        };
        total = query.Count();
        // Сначала считаем смещение в long: номер страницы может быть близок к int.MaxValue.
        var offset = (long)(page - 1) * pageSize;
        if (offset >= total) return [];
        return query.OrderBy(entry => entry.Details.Date)
            .ThenBy(entry => entry.Details.StartTime)
            .ThenBy(entry => entry.Details.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .AsEnumerable()
            .Select(entry => entry.ToLesson())
            .ToArray();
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
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Другой запрос уже удалил занятие. Транзакция откатит новые записи справочников.
            return false;
        }
        transaction.Commit();
        return true;
    }

    public bool Delete(int id) => db.Lessons.Where(row => row.Id == id).ExecuteDelete() == 1;

    private void SetDetails(LessonRow row, LessonDetails details)
    {
        row.Date = details.Date;
        row.StartTime = details.StartTime;
        row.EndTime = details.EndTime;
        row.SubjectId = LookupId($"""
            INSERT INTO subjects(name) VALUES ({details.Subject})
            ON CONFLICT (name) DO UPDATE SET name = EXCLUDED.name
            RETURNING id
            """);
        row.TeacherId = LookupId($"""
            INSERT INTO teachers(name) VALUES ({details.Teacher})
            ON CONFLICT (name) DO UPDATE SET name = EXCLUDED.name
            RETURNING id
            """);
        row.RoomId = LookupId($"""
            INSERT INTO rooms(name) VALUES ({details.Room})
            ON CONFLICT (name) DO UPDATE SET name = EXCLUDED.name
            RETURNING id
            """);
    }

    // RETURNING даёт ID и при вставке, и при совпадении имени. EF передаёт значения параметрами.
    private int LookupId(FormattableString command) =>
        db.Database.SqlQuery<int>(command).AsEnumerable().Single();
}
