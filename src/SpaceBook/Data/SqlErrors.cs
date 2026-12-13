using Microsoft.Data.SqlClient;

namespace SpaceBook.Data;

/// <summary>Ошибка бизнес-правила, текст показывается пользователю как есть.</summary>
public class ValidationException : Exception
{
    public ValidationException(string message) : base(message) { }
}

/// <summary>
/// Преобразование технических ошибок SQL Server в понятные сообщения.
/// Номера 50001–50003 — THROW из триггера dbo.trg_Bookings_Validate, 50010 — из процедуры отчёта.
/// </summary>
public static class SqlErrors
{
    public static Exception Translate(SqlException ex) => ex.Number switch
    {
        2601 or 2627 => new ValidationException(
            "Нарушено ограничение уникальности: такая запись уже существует."),
        547 => new ValidationException(
            "Нельзя выполнить операцию: запись связана с другими данными."),
        50001 => new ValidationException(
            "Интервал пересекается с существующей бронью этой комнаты."),
        50002 => new ValidationException(
            "Число участников превышает вместимость помещения."),
        50003 => new ValidationException(
            "У сотрудника уже есть бронь на пересекающийся интервал."),
        50010 => new ValidationException(
            "Дата окончания периода не может быть раньше даты начала."),
        3609 => new ValidationException(
            "Операция отменена: нарушено бизнес-правило бронирования (пересечение интервалов, вместимость или рабочие часы)."),
        _ => ex
    };
}
