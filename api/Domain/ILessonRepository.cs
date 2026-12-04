namespace Raspisanie.Api.Domain;

public interface ILessonRepository
{
    IReadOnlyList<Lesson> GetAll();
    IReadOnlyList<Lesson> List(DateOnly? date, string? search, string? attendance, int page, int pageSize, out int total);
    Lesson? Find(int id);
    IReadOnlyList<Lesson> AddRange(IReadOnlyList<LessonDetails> details);
    bool Update(int id, LessonDetails details);
    bool Delete(int id);
}
