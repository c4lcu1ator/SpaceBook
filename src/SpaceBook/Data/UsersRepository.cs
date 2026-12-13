using Microsoft.Data.SqlClient;
using SpaceBook.Models;

namespace SpaceBook.Data;

public sealed class UsersRepository
{
    private const string SelectSql = """
        SELECT user_id, full_name, email, phone, department, is_active, created_at
        FROM dbo.users
        WHERE (@search IS NULL
               OR full_name LIKE @like
               OR email LIKE @like
               OR ISNULL(department, N'') LIKE @like)
        ORDER BY full_name;
        """;

    public async Task<List<User>> GetAllAsync(string? search = null, CancellationToken ct = default)
    {
        var result = new List<User>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand(SelectSql, connection);
        command.Parameters.Add(Db.Param("@search", string.IsNullOrWhiteSpace(search) ? null : search.Trim()));
        command.Parameters.Add(Db.Param("@like", string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%"));

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(Map(reader));
        }

        return result;
    }

    public async Task<int> InsertAsync(User user, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO dbo.users (full_name, email, phone, department, is_active)
            OUTPUT INSERTED.user_id
            VALUES (@name, @email, @phone, @department, @isActive);
            """;

        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand(sql, connection);
            AddParameters(command, user);
            return (int)(await command.ExecuteScalarAsync(ct))!;
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    public async Task UpdateAsync(User user, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE dbo.users
            SET full_name = @name, email = @email, phone = @phone,
                department = @department, is_active = @isActive
            WHERE user_id = @id;
            """;

        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand(sql, connection);
            AddParameters(command, user);
            command.Parameters.Add(Db.Param("@id", user.UserId));
            await command.ExecuteNonQueryAsync(ct);
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    public async Task DeleteAsync(int userId, CancellationToken ct = default)
    {
        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand("DELETE FROM dbo.users WHERE user_id = @id;", connection);
            command.Parameters.Add(Db.Param("@id", userId));
            await command.ExecuteNonQueryAsync(ct);
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    private static void AddParameters(SqlCommand command, User user)
    {
        command.Parameters.Add(Db.Param("@name", user.FullName.Trim()));
        command.Parameters.Add(Db.Param("@email", user.Email.Trim()));
        command.Parameters.Add(Db.Param("@phone", string.IsNullOrWhiteSpace(user.Phone) ? null : user.Phone.Trim()));
        command.Parameters.Add(Db.Param("@department", string.IsNullOrWhiteSpace(user.Department) ? null : user.Department.Trim()));
        command.Parameters.Add(Db.Param("@isActive", user.IsActive));
    }

    private static User Map(SqlDataReader reader) => new()
    {
        UserId = reader.GetInt32(0),
        FullName = reader.GetString(1),
        Email = reader.GetString(2),
        Phone = reader.IsDBNull(3) ? null : reader.GetString(3),
        Department = reader.IsDBNull(4) ? null : reader.GetString(4),
        IsActive = reader.GetBoolean(5),
        CreatedAt = reader.GetDateTime(6)
    };
}
