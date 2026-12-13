using System.Data;
using Microsoft.Data.SqlClient;
using SpaceBook.Models;

namespace SpaceBook.Data;

public sealed class BookingsRepository
{
    private const string SelectSql = """
        SELECT booking_id, room_id, room_number, room_name, room_capacity,
               building_id, building_name, user_id, user_name, department,
               status_id, status_code, status_name, starts_at, ends_at,
               purpose, attendees, created_at, cancelled_at, cancel_reason
        FROM dbo.vw_bookings
        WHERE starts_at < @to
          AND ends_at   > @from
          AND (@roomId  IS NULL OR room_id = @roomId)
          AND (@userId  IS NULL OR user_id = @userId)
          AND (@status  IS NULL OR status_code = @status)
          AND (@search  IS NULL
               OR ISNULL(purpose, N'') LIKE @like
               OR room_number LIKE @like
               OR ISNULL(room_name, N'') LIKE @like
               OR user_name LIKE @like)
        ORDER BY starts_at;
        """;

    public async Task<List<Booking>> GetAsync(BookingFilter filter, CancellationToken ct = default)
    {
        var result = new List<Booking>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand(SelectSql, connection);

        command.Parameters.Add(Db.Param("@from", filter.From.Date));
        command.Parameters.Add(Db.Param("@to", filter.To.Date.AddDays(1)));
        command.Parameters.Add(Db.Param("@roomId", filter.RoomId));
        command.Parameters.Add(Db.Param("@userId", filter.UserId));
        command.Parameters.Add(Db.Param("@status", string.IsNullOrWhiteSpace(filter.StatusCode) ? null : filter.StatusCode));
        command.Parameters.Add(Db.Param("@search", string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim()));
        command.Parameters.Add(Db.Param("@like", string.IsNullOrWhiteSpace(filter.Search) ? null : $"%{filter.Search.Trim()}%"));

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(Map(reader));
        }

        return result;
    }

    /// <summary>Брони на день — для календаря занятости.</summary>
    public async Task<List<Booking>> GetForDayAsync(DateTime day, int? buildingId = null, CancellationToken ct = default)
    {
        const string sql = """
            SELECT booking_id, room_id, room_number, room_name, room_capacity,
                   building_id, building_name, user_id, user_name, department,
                   status_id, status_code, status_name, starts_at, ends_at,
                   purpose, attendees, created_at, cancelled_at, cancel_reason
            FROM dbo.vw_bookings
            WHERE starts_at < @dayEnd
              AND ends_at   > @dayStart
              AND (@buildingId IS NULL OR building_id = @buildingId)
            ORDER BY starts_at;
            """;

        var result = new List<Booking>();
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add(Db.Param("@dayStart", day.Date));
        command.Parameters.Add(Db.Param("@dayEnd", day.Date.AddDays(1)));
        command.Parameters.Add(Db.Param("@buildingId", buildingId));

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(Map(reader));
        }

        return result;
    }

    /// <summary>
    /// Создание брони в транзакции с уровнем SERIALIZABLE.
    /// Проверка свободного интервала и INSERT выполняются как одна
    /// атомарная операция: диапазонный lock не даёт двум клиентам
    /// одновременно занять один и тот же слот.
    /// </summary>
    public async Task<int> CreateAsync(BookingCreateRequest request, CancellationToken ct = default)
    {
        await using var connection = await Db.OpenAsync(ct);
        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        try
        {
            // 1. Помещение существует и активно, заодно берём вместимость.
            var capacity = await GetRoomCapacityAsync(connection, transaction, request.RoomId, ct);
            if (capacity is null)
            {
                throw new ValidationException("Помещение не найдено или недоступно для бронирования.");
            }

            if (request.Attendees is { } attendees && attendees > capacity)
            {
                throw new ValidationException(
                    $"Число участников ({attendees}) превышает вместимость помещения ({capacity}).");
            }

            // 2. Пересечение по помещению.
            if (await HasOverlapAsync(connection, transaction, "room_id", request.RoomId,
                    request.StartsAt, request.EndsAt, ct))
            {
                throw new ValidationException(
                    "Интервал пересекается с существующей бронью этой комнаты.");
            }

            // 3. Пересечение по пользователю (сотрудник не может быть в двух местах).
            if (await HasOverlapAsync(connection, transaction, "user_id", request.UserId,
                    request.StartsAt, request.EndsAt, ct))
            {
                throw new ValidationException(
                    "У сотрудника уже есть бронь на это время.");
            }

            // 4. Запись брони.
            const string insertSql = """
                INSERT INTO dbo.bookings
                    (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees)
                OUTPUT INSERTED.booking_id
                VALUES (@roomId, @userId,
                        (SELECT status_id FROM dbo.booking_statuses WHERE code = 'active'),
                        @startsAt, @endsAt, @purpose, @attendees);
                """;

            await using var insert = new SqlCommand(insertSql, connection, transaction);
            insert.Parameters.Add(Db.Param("@roomId", request.RoomId));
            insert.Parameters.Add(Db.Param("@userId", request.UserId));
            insert.Parameters.Add(Db.Param("@startsAt", request.StartsAt));
            insert.Parameters.Add(Db.Param("@endsAt", request.EndsAt));
            insert.Parameters.Add(Db.Param("@purpose", string.IsNullOrWhiteSpace(request.Purpose) ? null : request.Purpose.Trim()));
            insert.Parameters.Add(Db.Param("@attendees", request.Attendees));

            var id = (int)(await insert.ExecuteScalarAsync(ct))!;
            await transaction.CommitAsync(ct);
            return id;
        }
        catch (SqlException ex)
        {
            await SafeRollbackAsync(transaction);
            throw SqlErrors.Translate(ex);
        }
        catch
        {
            await SafeRollbackAsync(transaction);
            throw;
        }
    }

    /// <summary>Отмена брони: статус меняется, запись остаётся в истории.</summary>
    public async Task CancelAsync(int bookingId, string? reason, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE dbo.bookings
            SET status_id = (SELECT status_id FROM dbo.booking_statuses WHERE code = 'cancelled'),
                cancelled_at = SYSDATETIME(),
                cancel_reason = @reason
            WHERE booking_id = @id
              AND status_id <> (SELECT status_id FROM dbo.booking_statuses WHERE code = 'cancelled');

            SELECT @@ROWCOUNT;
            """;

        try
        {
            await using var connection = await Db.OpenAsync(ct);
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add(Db.Param("@id", bookingId));
            command.Parameters.Add(Db.Param("@reason", string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()));

            var affected = Convert.ToInt32(await command.ExecuteScalarAsync(ct));
            if (affected == 0)
            {
                throw new ValidationException("Бронь уже отменена.");
            }
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }
    }

    private static async Task<short?> GetRoomCapacityAsync(
        SqlConnection connection, SqlTransaction transaction, int roomId, CancellationToken ct)
    {
        await using var command = new SqlCommand(
            "SELECT capacity FROM dbo.rooms WHERE room_id = @id AND is_active = 1;",
            connection, transaction);
        command.Parameters.Add(Db.Param("@id", roomId));

        var value = await command.ExecuteScalarAsync(ct);
        return value is null or DBNull ? null : Convert.ToInt16(value);
    }

    private static async Task<bool> HasOverlapAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string column,
        int id,
        DateTime startsAt,
        DateTime endsAt,
        CancellationToken ct)
    {
        // column — имя столбца из белого списка (room_id / user_id), не пользовательский ввод.
        var sql = $"""
            SELECT COUNT(*)
            FROM dbo.bookings b
            JOIN dbo.booking_statuses s ON s.status_id = b.status_id
            WHERE b.{column} = @id
              AND s.code <> 'cancelled'
              AND b.starts_at < @endsAt
              AND b.ends_at   > @startsAt;
            """;

        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add(Db.Param("@id", id));
        command.Parameters.Add(Db.Param("@startsAt", startsAt));
        command.Parameters.Add(Db.Param("@endsAt", endsAt));

        return Convert.ToInt32(await command.ExecuteScalarAsync(ct)) > 0;
    }

    private static async Task SafeRollbackAsync(SqlTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync();
        }
        catch (InvalidOperationException)
        {
            // Транзакция уже откатана триггером.
        }
        catch (SqlException)
        {
            // Соединение закрыто или транзакция завершена сервером.
        }
    }

    private static Booking Map(SqlDataReader reader) => new()
    {
        BookingId = reader.GetInt32(0),
        RoomId = reader.GetInt32(1),
        RoomNumber = reader.GetString(2),
        RoomName = reader.IsDBNull(3) ? null : reader.GetString(3),
        RoomCapacity = reader.GetInt16(4),
        BuildingId = reader.GetInt32(5),
        BuildingName = reader.GetString(6),
        UserId = reader.GetInt32(7),
        UserName = reader.GetString(8),
        Department = reader.IsDBNull(9) ? null : reader.GetString(9),
        StatusId = reader.GetByte(10),
        StatusCode = reader.GetString(11),
        StatusName = reader.GetString(12),
        StartsAt = reader.GetDateTime(13),
        EndsAt = reader.GetDateTime(14),
        Purpose = reader.IsDBNull(15) ? null : reader.GetString(15),
        Attendees = reader.IsDBNull(16) ? null : reader.GetInt16(16),
        CreatedAt = reader.GetDateTime(17),
        CancelledAt = reader.IsDBNull(18) ? null : reader.GetDateTime(18),
        CancelReason = reader.IsDBNull(19) ? null : reader.GetString(19)
    };
}
