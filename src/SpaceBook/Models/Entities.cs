namespace SpaceBook.Models;

public sealed class Building
{
    public int BuildingId { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string? City { get; set; }
    public byte? Floors { get; set; }
    public bool IsActive { get; set; } = true;

    public string DisplayName => $"{Name} · {Address}";
}

public sealed class Room
{
    public int RoomId { get; set; }
    public int BuildingId { get; set; }
    public string BuildingName { get; set; } = "";
    public string Number { get; set; } = "";
    public string? Name { get; set; }
    public short? Floor { get; set; }
    public short Capacity { get; set; }
    public string? RoomType { get; set; }
    public decimal? HourlyRate { get; set; }
    public bool IsActive { get; set; } = true;
    public string Amenities { get; set; } = "";

    public string Title => string.IsNullOrWhiteSpace(Name) ? Number : $"{Number} · {Name}";
    public string DisplayName => $"{BuildingName}, {Number}";
    public string CapacityText => $"{Capacity} чел.";
}

public sealed class User
{
    public int UserId { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public string? Department { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(Department)
        ? FullName
        : $"{FullName} ({Department})";
}

public sealed class BookingStatus
{
    public byte StatusId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class Amenity
{
    public int AmenityId { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Booking
{
    public int BookingId { get; set; }
    public int RoomId { get; set; }
    public string RoomNumber { get; set; } = "";
    public string? RoomName { get; set; }
    public short RoomCapacity { get; set; }
    public int BuildingId { get; set; }
    public string BuildingName { get; set; } = "";
    public int UserId { get; set; }
    public string UserName { get; set; } = "";
    public string? Department { get; set; }
    public byte StatusId { get; set; }
    public string StatusCode { get; set; } = "";
    public string StatusName { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public string? Purpose { get; set; }
    public short? Attendees { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public string RoomTitle => string.IsNullOrWhiteSpace(RoomName)
        ? $"{BuildingName}, {RoomNumber}"
        : $"{BuildingName}, {RoomNumber} · {RoomName}";

    public string TimeRange => $"{StartsAt:dd.MM.yyyy HH:mm} — {EndsAt:HH:mm}";

    public string AttendeesText => Attendees?.ToString() ?? "—";
}

public sealed class BookingFilter
{
    public DateTime From { get; set; } = DateTime.Today;
    public DateTime To { get; set; } = DateTime.Today.AddDays(7);
    public int? RoomId { get; set; }
    public int? UserId { get; set; }
    public string? StatusCode { get; set; }
    public string? Search { get; set; }
}

public sealed class BookingCreateRequest
{
    public int RoomId { get; set; }
    public int UserId { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public string? Purpose { get; set; }
    public short? Attendees { get; set; }
}

public sealed class FreeSlot
{
    public DateTime Start { get; set; }
    public DateTime End { get; set; }

    public string StartText => Start.ToString("HH:mm");
    public string EndText => End.ToString("HH:mm");
    public string RangeText => $"{Start:HH:mm} — {End:HH:mm}";
    public double Hours => (End - Start).TotalHours;
}
