namespace Raspisanie.Api.Domain;

public interface IAttendanceRepository
{
    bool Mark(int lessonId, bool? isPresent);
}
