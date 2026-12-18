using Raspisanie.Api.Application;
using Raspisanie.Api.Domain;

namespace Raspisanie.Tests;

public sealed class LessonTests
{
    private static LessonDetails Details(string subject = "Математика") =>
        new(new(2026, 10, 23), new(9, 0), new(10, 30), subject, "Преподаватель", "101");

    [Fact]
    public void ChangingDetailsPreservesAttendanceAndIdentity()
    {
        var original = new Lesson(7, Details(), true);
        var changed = original.ChangeDetails(Details("Физика"));
        Assert.Equal(7, changed.Id);
        Assert.True(changed.IsAttended);
        Assert.Equal("Физика", changed.Details.Subject);
        Assert.Equal("Математика", original.Details.Subject);
    }

    [Fact]
    public void InvalidTimeAndBlankSubjectAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new LessonDetails(new(2026, 10, 23), new(10, 0), new(9, 0), "Предмет", "Преподаватель", "1"));
        Assert.Throws<ArgumentException>(() => Details("   "));
    }

    [Fact]
    public void ImportDecodesEntitiesAndRemovesRoomPrefix()
    {
        var parser = new ScheduleParser();
        var lesson = Assert.Single(parser.Parse(Html("Математика &amp; логика")));
        Assert.Equal("Математика & логика", lesson.Subject);
        Assert.Equal("101", lesson.Room);
    }

    internal static string Html(string subject) => $"""
        <div class="day"><div class="date"><p>25.10.2026</p></div>
          <div class="day_lesson"><div class="num_time"><p>1</p><p>09:00 - 10:30</p></div>
            <div class="lessen_info"><p class="name">{subject}</p><p>Преподаватель</p></div>
            <div class="lessen_info"><p>Аудитория: 101</p></div>
          </div>
        </div>
        """;
}
