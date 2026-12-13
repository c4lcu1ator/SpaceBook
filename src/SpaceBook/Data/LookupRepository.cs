using Microsoft.Data.SqlClient;
using SpaceBook.Models;

namespace SpaceBook.Data;

/// <summary>Справочники для выпадающих списков.</summary>
public sealed class LookupRepository
{
    private static readonly List<BookingStatus> StatusCache = new();

    public async Task<List<BookingStatus>> GetStatusesAsync(CancellationToken ct = default)
    {
        if (StatusCache.Count > 0)
        {
            return StatusCache;
        }

        var result = new List<BookingStatus>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand(
            "SELECT status_id, code, name FROM dbo.booking_statuses ORDER BY status_id;", connection);

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new BookingStatus
            {
                StatusId = reader.GetByte(0),
                Code = reader.GetString(1),
                Name = reader.GetString(2)
            });
        }

        StatusCache.AddRange(result);
        return result;
    }

    public async Task<List<Amenity>> GetAmenitiesAsync(CancellationToken ct = default)
    {
        var result = new List<Amenity>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand(
            "SELECT amenity_id, name FROM dbo.amenities ORDER BY name;", connection);

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new Amenity
            {
                AmenityId = reader.GetInt32(0),
                Name = reader.GetString(1)
            });
        }

        return result;
    }

    public async Task<List<Room>> GetRoomsForComboAsync(CancellationToken ct = default)
    {
        var result = new List<Room>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand("""
            SELECT r.room_id, r.number, r.name, r.capacity, b.name
            FROM dbo.rooms r
            JOIN dbo.buildings b ON b.building_id = r.building_id
            WHERE r.is_active = 1 AND b.is_active = 1
            ORDER BY b.name, r.number;
            """, connection);

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new Room
            {
                RoomId = reader.GetInt32(0),
                Number = reader.GetString(1),
                Name = reader.IsDBNull(2) ? null : reader.GetString(2),
                Capacity = reader.GetInt16(3),
                BuildingName = reader.GetString(4)
            });
        }

        return result;
    }

    public async Task<List<User>> GetUsersForComboAsync(CancellationToken ct = default)
    {
        var result = new List<User>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand("""
            SELECT user_id, full_name, department
            FROM dbo.users
            WHERE is_active = 1
            ORDER BY full_name;
            """, connection);

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new User
            {
                UserId = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Department = reader.IsDBNull(2) ? null : reader.GetString(2)
            });
        }

        return result;
    }
}
