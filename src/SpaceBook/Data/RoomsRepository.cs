using Microsoft.Data.SqlClient;
using SpaceBook.Models;

namespace SpaceBook.Data;

public sealed class RoomsRepository
{
    private const string SelectSql = """
        SELECT r.room_id, r.building_id, b.name AS building_name, r.number, r.name,
               r.floor, r.capacity, r.room_type, r.hourly_rate, r.is_active,
               ISNULL(STRING_AGG(a.name, N', '), N'') AS amenities
        FROM dbo.rooms r
        JOIN dbo.buildings b ON b.building_id = r.building_id
        LEFT JOIN dbo.room_amenities ra ON ra.room_id = r.room_id
        LEFT JOIN dbo.amenities a ON a.amenity_id = ra.amenity_id
        WHERE (@search IS NULL
               OR r.number LIKE @like
               OR ISNULL(r.name, N'') LIKE @like
               OR b.name LIKE @like)
          AND (@buildingId IS NULL OR r.building_id = @buildingId)
          AND (@minCapacity IS NULL OR r.capacity >= @minCapacity)
          AND (@amenityId IS NULL OR EXISTS (
                SELECT 1 FROM dbo.room_amenities x
                WHERE x.room_id = r.room_id AND x.amenity_id = @amenityId))
        GROUP BY r.room_id, r.building_id, b.name, r.number, r.name,
                 r.floor, r.capacity, r.room_type, r.hourly_rate, r.is_active
        ORDER BY b.name, r.number;
        """;

    public async Task<List<Room>> GetAllAsync(
        string? search = null,
        int? buildingId = null,
        short? minCapacity = null,
        int? amenityId = null,
        CancellationToken ct = default)
    {
        var result = new List<Room>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand(SelectSql, connection);

        command.Parameters.Add(Db.Param("@search", string.IsNullOrWhiteSpace(search) ? null : search.Trim()));
        command.Parameters.Add(Db.Param("@like", string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%"));
        command.Parameters.Add(Db.Param("@buildingId", buildingId));
        command.Parameters.Add(Db.Param("@minCapacity", minCapacity));
        command.Parameters.Add(Db.Param("@amenityId", amenityId));

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(Map(reader));
        }

        return result;
    }

    public async Task<Room?> GetByIdAsync(int roomId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT r.room_id, r.building_id, b.name, r.number, r.name,
                   r.floor, r.capacity, r.room_type, r.hourly_rate, r.is_active,
                   ISNULL(STRING_AGG(a.name, N', '), N'')
            FROM dbo.rooms r
            JOIN dbo.buildings b ON b.building_id = r.building_id
            LEFT JOIN dbo.room_amenities ra ON ra.room_id = r.room_id
            LEFT JOIN dbo.amenities a ON a.amenity_id = ra.amenity_id
            WHERE r.room_id = @id
            GROUP BY r.room_id, r.building_id, b.name, r.number, r.name,
                     r.floor, r.capacity, r.room_type, r.hourly_rate, r.is_active;
            """;

        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add(Db.Param("@id", roomId));

        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Map(reader) : null;
    }

    public async Task<int> InsertAsync(Room room, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO dbo.rooms
                (building_id, number, name, floor, capacity, room_type, hourly_rate, is_active)
            OUTPUT INSERTED.room_id
            VALUES (@buildingId, @number, @name, @floor, @capacity, @roomType, @hourlyRate, @isActive);
            """;

        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand(sql, connection);
            AddParameters(command, room);
            return (int)(await command.ExecuteScalarAsync(ct))!;
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    public async Task UpdateAsync(Room room, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE dbo.rooms
            SET building_id = @buildingId, number = @number, name = @name, floor = @floor,
                capacity = @capacity, room_type = @roomType, hourly_rate = @hourlyRate,
                is_active = @isActive
            WHERE room_id = @id;
            """;

        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand(sql, connection);
            AddParameters(command, room);
            command.Parameters.Add(Db.Param("@id", room.RoomId));
            await command.ExecuteNonQueryAsync(ct);
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    public async Task DeleteAsync(int roomId, CancellationToken ct = default)
    {
        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand("DELETE FROM dbo.rooms WHERE room_id = @id;", connection);
            command.Parameters.Add(Db.Param("@id", roomId));
            await command.ExecuteNonQueryAsync(ct);
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    public async Task<List<int>> GetAmenityIdsAsync(int roomId, CancellationToken ct = default)
    {
        var ids = new List<int>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand(
            "SELECT amenity_id FROM dbo.room_amenities WHERE room_id = @id;", connection);
        command.Parameters.Add(Db.Param("@id", roomId));

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            ids.Add(reader.GetInt32(0));
        }

        return ids;
    }

    /// <summary>Перезапись набора удобств помещения в одной транзакции.</summary>
    public async Task SaveAmenitiesAsync(int roomId, IReadOnlyCollection<int> amenityIds, CancellationToken ct = default)
    {
        await using var connection = await Db.OpenAsync(ct);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(ct);
        try
        {
            await using (var delete = new SqlCommand(
                "DELETE FROM dbo.room_amenities WHERE room_id = @id;", connection, transaction))
            {
                delete.Parameters.Add(Db.Param("@id", roomId));
                await delete.ExecuteNonQueryAsync(ct);
            }

            foreach (var amenityId in amenityIds.Distinct())
            {
                await using var insert = new SqlCommand(
                    "INSERT INTO dbo.room_amenities (room_id, amenity_id) VALUES (@room, @amenity);",
                    connection, transaction);
                insert.Parameters.Add(Db.Param("@room", roomId));
                insert.Parameters.Add(Db.Param("@amenity", amenityId));
                await insert.ExecuteNonQueryAsync(ct);
            }

            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    private static void AddParameters(SqlCommand command, Room room)
    {
        command.Parameters.Add(Db.Param("@buildingId", room.BuildingId));
        command.Parameters.Add(Db.Param("@number", room.Number.Trim()));
        command.Parameters.Add(Db.Param("@name", string.IsNullOrWhiteSpace(room.Name) ? null : room.Name.Trim()));
        command.Parameters.Add(Db.Param("@floor", room.Floor));
        command.Parameters.Add(Db.Param("@capacity", room.Capacity));
        command.Parameters.Add(Db.Param("@roomType", string.IsNullOrWhiteSpace(room.RoomType) ? null : room.RoomType.Trim()));
        command.Parameters.Add(Db.Param("@hourlyRate", room.HourlyRate));
        command.Parameters.Add(Db.Param("@isActive", room.IsActive));
    }

    private static Room Map(SqlDataReader reader) => new()
    {
        RoomId = reader.GetInt32(0),
        BuildingId = reader.GetInt32(1),
        BuildingName = reader.GetString(2),
        Number = reader.GetString(3),
        Name = reader.IsDBNull(4) ? null : reader.GetString(4),
        Floor = reader.IsDBNull(5) ? null : reader.GetInt16(5),
        Capacity = reader.GetInt16(6),
        RoomType = reader.IsDBNull(7) ? null : reader.GetString(7),
        HourlyRate = reader.IsDBNull(8) ? null : reader.GetDecimal(8),
        IsActive = reader.GetBoolean(9),
        Amenities = reader.IsDBNull(10) ? "" : reader.GetString(10)
    };
}
