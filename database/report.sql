/* =====================================================================
   SpaceBook — отчёт «Занятость помещений по периодам»
   Файл report.sql: хранимая процедура отчёта.

   Параметры:
     @date_from   — начало периода (включительно)
     @date_to     — конец периода (включительно)
     @building_id — необязательный фильтр по зданию

   Возвращает по каждому активному помещению:
     число броней, занятые часы, процент занятости (от 14 рабочих
     часов в сутки) и расчётную стоимость по часовому тарифу.

   Отменённые брони в расчёт не входят; брони, выходящие за границы
   периода, обрезаются по периоду.
   ===================================================================== */
USE SpaceBook;
GO

CREATE OR ALTER PROCEDURE dbo.sp_Report_Occupancy
    @date_from   DATE,
    @date_to     DATE,
    @building_id INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @date_to < @date_from
    BEGIN
        ;THROW 50010, N'Дата окончания периода не может быть раньше даты начала.', 1;
    END

    DECLARE @days INT = DATEDIFF(DAY, @date_from, @date_to) + 1;
    DECLARE @work_hours_per_day DECIMAL(5,2) = 14.00;  -- 08:00–22:00
    DECLARE @period_start DATETIME2(0) = CAST(@date_from AS DATETIME2(0));
    DECLARE @period_end   DATETIME2(0) = DATEADD(DAY, 1, CAST(@date_to AS DATETIME2(0)));

    ;WITH clipped AS
    (
        SELECT
            b.room_id,
            CASE WHEN b.starts_at < @period_start THEN @period_start ELSE b.starts_at END AS starts_at,
            CASE WHEN b.ends_at   > @period_end   THEN @period_end   ELSE b.ends_at   END AS ends_at
        FROM dbo.bookings b
        JOIN dbo.booking_statuses s ON s.status_id = b.status_id
        WHERE s.code <> 'cancelled'
          AND b.starts_at < @period_end
          AND b.ends_at   > @period_start
    )
    SELECT
        bld.name                                   AS building_name,
        r.number                                   AS room_number,
        ISNULL(r.name, N'')                        AS room_name,
        r.capacity                                 AS capacity,
        r.hourly_rate                              AS hourly_rate,
        COUNT(c.room_id)                           AS bookings_count,
        CAST(ISNULL(SUM(DATEDIFF(MINUTE, c.starts_at, c.ends_at)), 0) / 60.0 AS DECIMAL(10,2)) AS booked_hours,
        CAST(ROUND(
            100.0 * ISNULL(SUM(DATEDIFF(MINUTE, c.starts_at, c.ends_at)), 0)
            / (60.0 * @work_hours_per_day * @days), 1) AS DECIMAL(5,1))        AS occupancy_percent,
        CAST(ISNULL(SUM(DATEDIFF(MINUTE, c.starts_at, c.ends_at) / 60.0 * ISNULL(r.hourly_rate, 0)), 0)
             AS DECIMAL(12,2))                     AS revenue
    FROM dbo.rooms r
    JOIN dbo.buildings bld ON bld.building_id = r.building_id
    LEFT JOIN clipped c    ON c.room_id = r.room_id
    WHERE r.is_active = 1
      AND (@building_id IS NULL OR r.building_id = @building_id)
    GROUP BY bld.building_id, bld.name, r.room_id, r.number, r.name, r.capacity, r.hourly_rate
    ORDER BY bld.name, r.number;
END;
GO
