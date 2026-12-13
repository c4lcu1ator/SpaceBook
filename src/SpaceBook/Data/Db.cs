using System.Configuration;
using System.Data;
using Microsoft.Data.SqlClient;

namespace SpaceBook.Data;

/// <summary>
/// Точка доступа к базе данных: строка подключения и открытие соединения.
/// Строка подключения хранится в App.config (секция connectionStrings).
/// </summary>
public static class Db
{
    public static string ConnectionString { get; } = ResolveConnectionString();

    private static string ResolveConnectionString()
    {
        var section = ConfigurationManager.ConnectionStrings["SpaceBook"];
        if (section is null || string.IsNullOrWhiteSpace(section.ConnectionString))
        {
            throw new InvalidOperationException(
                "В App.config не найдена строка подключения с именем 'SpaceBook'.");
        }

        return section.ConnectionString;
    }

    public static async Task<SqlConnection> OpenAsync(CancellationToken ct = default)
    {
        var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(ct);
        return connection;
    }

    public static SqlParameter Param(string name, object? value) =>
        new(name, value ?? DBNull.Value);
}
