using Microsoft.Data.SqlClient;
using SpaceBook.Models;

namespace SpaceBook.Data;

public sealed class BuildingsRepository
{
    private const string SelectSql = """
        SELECT building_id, name, address, city, floors, is_active
        FROM dbo.buildings
        WHERE (@onlyActive = 0 OR is_active = 1)
        ORDER BY name;
        """;

    public async Task<List<Building>> GetAllAsync(bool onlyActive = false, CancellationToken ct = default)
    {
        var result = new List<Building>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand(SelectSql, connection);
        command.Parameters.Add(Db.Param("@onlyActive", onlyActive));

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new Building
            {
                BuildingId = reader.GetInt32(0),
                Name = reader.GetString(1),
                Address = reader.GetString(2),
                City = reader.IsDBNull(3) ? null : reader.GetString(3),
                Floors = reader.IsDBNull(4) ? null : reader.GetByte(4),
                IsActive = reader.GetBoolean(5)
            });
        }

        return result;
    }

    public async Task<int> InsertAsync(Building building, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO dbo.buildings (name, address, city, floors, is_active)
            OUTPUT INSERTED.building_id
            VALUES (@name, @address, @city, @floors, @isActive);
            """;

        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand(sql, connection);
            AddParameters(command, building);
            return (int)(await command.ExecuteScalarAsync(ct))!;
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    public async Task UpdateAsync(Building building, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE dbo.buildings
            SET name = @name, address = @address, city = @city, floors = @floors, is_active = @isActive
            WHERE building_id = @id;
            """;

        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand(sql, connection);
            AddParameters(command, building);
            command.Parameters.Add(Db.Param("@id", building.BuildingId));
            await command.ExecuteNonQueryAsync(ct);
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    public async Task DeleteAsync(int buildingId, CancellationToken ct = default)
    {
        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand("DELETE FROM dbo.buildings WHERE building_id = @id;", connection);
            command.Parameters.Add(Db.Param("@id", buildingId));
            await command.ExecuteNonQueryAsync(ct);
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    private static void AddParameters(SqlCommand command, Building building)
    {
        command.Parameters.Add(Db.Param("@name", building.Name.Trim()));
        command.Parameters.Add(Db.Param("@address", building.Address.Trim()));
        command.Parameters.Add(Db.Param("@city", string.IsNullOrWhiteSpace(building.City) ? null : building.City.Trim()));
        command.Parameters.Add(Db.Param("@floors", building.Floors));
        command.Parameters.Add(Db.Param("@isActive", building.IsActive));
    }
}
