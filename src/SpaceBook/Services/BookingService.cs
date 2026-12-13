using SpaceBook.Data;
using SpaceBook.Models;

namespace SpaceBook.Services;

/// <summary>
/// Предметные правила бронирования, которые проверяются до обращения к БД.
/// Проверка пересечений и запись выполняются в BookingsRepository
/// внутри транзакции SERIALIZABLE.
/// </summary>
public sealed class BookingService
{
    public const int WorkStartHour = 8;
    public const int WorkEndHour = 22;
    public const int MinDurationMinutes = 15;
    public const int MaxDurationMinutes = 480;

    private readonly BookingsRepository _bookings = new();

    public async Task<int> CreateAsync(BookingCreateRequest request, CancellationToken ct = default)
    {
        Validate(request);
        return await _bookings.CreateAsync(request, ct);
    }

    public async Task CancelAsync(int bookingId, string? reason, CancellationToken ct = default)
    {
        await _bookings.CancelAsync(bookingId, reason, ct);
    }

    /// <summary>Проверка правил, не требующих обращения к другим строкам БД.</summary>
    public static void Validate(BookingCreateRequest request)
    {
        if (request.StartsAt >= request.EndsAt)
        {
            throw new ValidationException("Окончание интервала должно быть позже начала.");
        }

        if (request.StartsAt.Date != request.EndsAt.Date)
        {
            throw new ValidationException("Бронь должна начинаться и заканчиваться в один день.");
        }

        var duration = request.EndsAt - request.StartsAt;
        if (duration.TotalMinutes < MinDurationMinutes)
        {
            throw new ValidationException($"Минимальная длительность брони — {MinDurationMinutes} минут.");
        }

        if (duration.TotalMinutes > MaxDurationMinutes)
        {
            throw new ValidationException($"Максимальная длительность брони — {MaxDurationMinutes / 60} часов.");
        }

        if (request.StartsAt.TimeOfDay < TimeSpan.FromHours(WorkStartHour) ||
            request.EndsAt.TimeOfDay > TimeSpan.FromHours(WorkEndHour))
        {
            throw new ValidationException(
                $"Бронировать можно только с {WorkStartHour}:00 до {WorkEndHour}:00.");
        }

        if (request.StartsAt < DateTime.Now.AddMinutes(-1))
        {
            throw new ValidationException("Нельзя создать бронь в прошлом.");
        }

        if (request.Attendees is <= 0)
        {
            throw new ValidationException("Число участников должно быть положительным.");
        }
    }

    /// <summary>Свободные интервалы помещения на день.</summary>
    public async Task<List<FreeSlot>> GetFreeSlotsAsync(
        int roomId, DateTime day, CancellationToken ct = default)
    {
        var dayStart = day.Date.AddHours(WorkStartHour);
        var dayEnd = day.Date.AddHours(WorkEndHour);

        var bookings = await _bookings.GetForDayAsync(day, null, ct);
        var busy = bookings
            .Where(b => b.RoomId == roomId && b.StatusCode != "cancelled")
            .Select(b => (Start: Max(b.StartsAt, dayStart), End: Min(b.EndsAt, dayEnd)))
            .Where(b => b.End > b.Start)
            .OrderBy(b => b.Start)
            .ToList();

        var slots = new List<FreeSlot>();
        var cursor = dayStart;

        foreach (var interval in busy)
        {
            if (interval.Start > cursor)
            {
                slots.Add(new FreeSlot { Start = cursor, End = interval.Start });
            }

            if (interval.End > cursor)
            {
                cursor = interval.End;
            }
        }

        if (cursor < dayEnd)
        {
            slots.Add(new FreeSlot { Start = cursor, End = dayEnd });
        }

        return slots;
    }

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
