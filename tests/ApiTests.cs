using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Raspisanie.Api.Application;
using Raspisanie.Api.Auth;

namespace Raspisanie.Tests;

[Trait("Category", "PostgreSQL")]
public sealed class ApiTests : IAsyncLifetime
{
    private readonly ScheduleFactory factory = new();
    private HttpClient client = null!;

    public async Task InitializeAsync() => client = await factory.Login("editor");

    private static object Details(string subject = "Физика") => new
    {
        date = "2026-10-25", startTime = "09:00:00", endTime = "10:30:00",
        subject, teacher = "Преподаватель", room = "101"
    };

    [Fact]
    public async Task CrudUsesExpectedStatusCodesAndPersistsChanges()
    {
        var created = await client.PostAsJsonAsync("/api/lessons", Details());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        var lesson = (await created.Content.ReadFromJsonAsync<LessonDto>())!;
        Assert.Null(lesson.IsAttended);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync($"/api/lessons/{lesson.Id}/attendance", new { isAttended = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/lessons/{lesson.Id}", Details("Химия"))).StatusCode);
        var updated = (await client.GetFromJsonAsync<LessonDto>(created.Headers.Location))!;
        Assert.Equal("Химия", updated.Subject);
        Assert.True(updated.IsAttended);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync($"/api/lessons/{lesson.Id}/attendance", new { isAttended = (bool?)null })).StatusCode);
        Assert.Null((await client.GetFromJsonAsync<LessonDto>(created.Headers.Location))!.IsAttended);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(created.Headers.Location)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(created.Headers.Location)).StatusCode);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageSize=-1")]
    [InlineData("date=2026-02-30")]
    [InlineData("attendance=unknown")]
    [InlineData("page=abc")]
    public async Task InvalidQueryReturnsBadRequest(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/lessons?{query}")).StatusCode);
    }

    [Fact]
    public async Task InvalidDatabaseTextReturnsBadRequest()
    {
        var response = await client.PostAsJsonAsync("/api/lessons", Details("Физика\0"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var search = await client.GetAsync("/api/lessons?search=%00");
        Assert.Equal(HttpStatusCode.BadRequest, search.StatusCode);
    }

    [Fact]
    public async Task SearchTreatsWildcardsAsText()
    {
        (await client.PostAsJsonAsync("/api/lessons", Details("Практика_100%"))).EnsureSuccessStatusCode();
        foreach (var term in new[] { "%", "_", "ПРАКТИКА" })
        {
            var url = "/api/lessons?search=" + Uri.EscapeDataString(term);
            var result = await client.GetFromJsonAsync<JsonElement>(url);
            Assert.Equal(1, result.GetProperty("total").GetInt32());
        }
    }

    [Fact]
    public async Task ListAppliesFiltersAndPagination()
    {
        using var first = JsonDocument.Parse(await client.GetStringAsync("/api/lessons?page=1&pageSize=2"));
        using var second = JsonDocument.Parse(await client.GetStringAsync("/api/lessons?page=2&pageSize=2"));
        Assert.Equal(4, first.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(2, first.RootElement.GetProperty("items").GetArrayLength());
        Assert.NotEqual(first.RootElement.GetProperty("items")[0].GetProperty("id").GetInt32(), second.RootElement.GetProperty("items")[0].GetProperty("id").GetInt32());
        var search = Uri.EscapeDataString("базы");
        using var filtered = JsonDocument.Parse(await client.GetStringAsync($"/api/lessons?date=2026-10-23&search={search}&attendance=absent"));
        Assert.Equal(1, filtered.RootElement.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"subject\":\"Предмет\"}")]
    [InlineData("{\"date\":\"2026-10-25\",\"startTime\":\"10:00:00\",\"endTime\":\"09:00:00\",\"subject\":\"Предмет\",\"teacher\":\"Т\",\"room\":\"1\"}")]
    public async Task InvalidLessonReturnsBadRequest(string json)
    {
        var response = await client.PostAsync("/api/lessons", new StringContent(json, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EmptyAttendanceBodyDoesNotEraseExistingMark()
    {
        var response = await client.PatchAsJsonAsync("/api/lessons/1/attendance", new { });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await client.GetFromJsonAsync<LessonDto>("/api/lessons/1"))!.IsAttended);
    }

    [Fact]
    public async Task ImportAndStatisticsAreRealEndpoints()
    {
        var response = await client.PostAsJsonAsync("/api/lessons/import", new { html = LessonTests.Html("Физика") });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var imported = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, imported.RootElement.GetProperty("count").GetInt32());
        var stats = (await client.GetFromJsonAsync<Statistics>("/api/statistics"))!;
        Assert.Equal(5, stats.Total);
        Assert.Equal(50, stats.Percentage);
        Assert.Equal(3, stats.Unmarked);
    }

    [Fact]
    public async Task AttendancePercentageIgnoresUnmarkedAndEmptySchedules()
    {
        await client.PatchAsJsonAsync("/api/lessons/3/attendance", new { isAttended = true });
        var stats = (await client.GetFromJsonAsync<Statistics>("/api/statistics"))!;
        Assert.Equal(66.7, stats.Percentage);
        Assert.Equal(1, stats.Unmarked);
        for (var id = 1; id <= 4; id++)
            (await client.DeleteAsync($"/api/lessons/{id}")).EnsureSuccessStatusCode();
        stats = (await client.GetFromJsonAsync<Statistics>("/api/statistics"))!;
        Assert.Equal(0, stats.Percentage);
        Assert.Empty(stats.Subjects);
    }

    [Fact]
    public async Task LargePageDoesNotOverflow()
    {
        var result = await client.GetFromJsonAsync<JsonElement>("/api/lessons?page=2147483647&pageSize=100");
        Assert.Equal(0, result.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task InvalidImportDoesNotAddAnyLessons()
    {
        var html = LessonTests.Html("Верный предмет") + LessonTests.Html("");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/lessons/import", new { html })).StatusCode);
        Assert.Equal(4, (await client.GetFromJsonAsync<Statistics>("/api/statistics"))!.Total);
    }

    [Fact]
    public async Task LoginRejectsInvalidText()
    {
        using var guest = factory.CreateClient();
        var body = new { login = "student\0", password = Guid.NewGuid().ToString("N") };
        var response = await guest.PostAsJsonAsync("/api/auth/login", body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public void SetupRejectsPasswordsThatCannotBeEntered()
    {
        var valid = Guid.NewGuid().ToString("N");
        foreach (var invalid in new[] { new string(' ', 12), new string('a', 1025) })
        {
            Assert.Throws<ArgumentException>(() =>
                AccountSetup.Apply(factory.ConnectionString, invalid, valid, "editor"));
        }
    }

    [Fact]
    public async Task OnlyEditorCanImport()
    {
        var body = new { html = LessonTests.Html("Математика") };
        using var guest = factory.CreateClient();
        using var student = await factory.Login("student");
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/lessons")).StatusCode);
        var wrongPassword = new { login = "editor", password = Guid.NewGuid().ToString("N") };
        var login = await guest.PostAsJsonAsync("/api/auth/login", wrongPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsJsonAsync("/api/lessons/import", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsJsonAsync("/api/lessons/import", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsJsonAsync("/api/lessons", Details())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PutAsJsonAsync("/api/lessons/1", Details())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.DeleteAsync("/api/lessons/1")).StatusCode);
        Assert.Equal(4, (await student.GetFromJsonAsync<Statistics>("/api/statistics"))!.Total);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lessons/import", body)).StatusCode);
    }

    [Fact]
    public async Task MigratedAndNewMarksStayWithTheirOwner()
    {
        using var student = await factory.Login("student");
        const string lesson = "/api/lessons/1";
        var before = await student.GetFromJsonAsync<LessonDto>(lesson);
        Assert.Null(before!.IsAttended);

        var mark = await student.PatchAsJsonAsync(lesson + "/attendance", new { isAttended = false });
        mark.EnsureSuccessStatusCode();
        var studentLesson = await student.GetFromJsonAsync<LessonDto>(lesson);
        var editorLesson = await client.GetFromJsonAsync<LessonDto>(lesson);
        Assert.False(studentLesson!.IsAttended);
        Assert.True(editorLesson!.IsAttended);

        var filtered = await student.GetFromJsonAsync<JsonElement>("/api/lessons?attendance=absent");
        Assert.Equal(1, filtered.GetProperty("total").GetInt32());
        Assert.Equal(0, (await student.GetFromJsonAsync<Statistics>("/api/statistics"))!.Percentage);
        Assert.Equal(50, (await client.GetFromJsonAsync<Statistics>("/api/statistics"))!.Percentage);
    }

    [Fact]
    public async Task ExpiredTokenCannotReadLessons()
    {
        using var expired = factory.CreateClient();
        expired.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.ExpiredToken());
        Assert.Equal(HttpStatusCode.Unauthorized, (await expired.GetAsync("/api/lessons")).StatusCode);
    }

    public Task DisposeAsync()
    {
        client.Dispose();
        factory.Dispose();
        return Task.CompletedTask;
    }
}
