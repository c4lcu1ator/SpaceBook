/* =====================================================================
   SpaceBook — проверка бизнес-правил
   Файл tests.sql: сценарии проверки. Каждый негативный сценарий выполняется
   внутри транзакции и откатывается, поэтому данные не портятся.

   Запускать после schema.sql и seed.sql.
   ===================================================================== */
USE SpaceBook;
GO

SET NOCOUNT ON;
SET XACT_ABORT OFF;
GO

DECLARE @today DATE = CAST(GETDATE() AS DATE);
DECLARE @t0 DATETIME2(0) = CAST(@today AS DATETIME2(0));
DECLARE @week_later DATE = DATEADD(DAY, 6, @today);

PRINT N'--- 1. Отчёт по занятости за 7 дней ---';
EXEC dbo.sp_Report_Occupancy
     @date_from = @today,
     @date_to   = @week_later;
GO

PRINT N'--- 2. Проверка: конец раньше начала (ожидается ошибка CHECK) ---';
BEGIN TRY
    BEGIN TRANSACTION;
    INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees)
    SELECT r.room_id, u.user_id, 1,
           DATEADD(HOUR, 12, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
           DATEADD(HOUR, 11, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
           N'Некорректный интервал', 2
    FROM dbo.rooms r CROSS JOIN dbo.users u
    WHERE r.number = N'101' AND u.email = N'm.kurgansky@spacebook.ru';
    ROLLBACK TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    PRINT N'OK, ошибка перехвачена: ' + ERROR_MESSAGE();
END CATCH;
GO

PRINT N'--- 3. Проверка: пересечение с активной бронью (ожидается ошибка) ---';
BEGIN TRY
    BEGIN TRANSACTION;
    INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees)
    SELECT b.room_id, b.user_id, 1, DATEADD(MINUTE, 30, b.starts_at), DATEADD(MINUTE, 30, b.ends_at),
           N'Пересекающаяся бронь', 3
    FROM dbo.bookings b
    WHERE b.status_id = 1
      AND CAST(b.starts_at AS DATE) = CAST(GETDATE() AS DATE);
    ROLLBACK TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    PRINT N'OK, ошибка перехвачена: ' + ERROR_MESSAGE();
END CATCH;
GO

PRINT N'--- 4. Проверка: участников больше вместимости (ожидается ошибка) ---';
BEGIN TRY
    BEGIN TRANSACTION;
    INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees)
    SELECT r.room_id, u.user_id, 1,
           DATEADD(HOUR, 20, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
           DATEADD(HOUR, 21, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
           N'Слишком много участников', 999
    FROM dbo.rooms r CROSS JOIN dbo.users u
    WHERE r.number = N'101' AND u.email = N'z.soloviev@spacebook.ru';
    ROLLBACK TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    PRINT N'OK, ошибка перехвачена: ' + ERROR_MESSAGE();
END CATCH;
GO

PRINT N'--- 5. Проверка: бронь вне рабочих часов (ожидается ошибка CHECK) ---';
BEGIN TRY
    BEGIN TRANSACTION;
    INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees)
    SELECT r.room_id, u.user_id, 1,
           DATEADD(HOUR, 22, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
           DATEADD(HOUR, 23, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
           N'Ночная бронь', 2
    FROM dbo.rooms r CROSS JOIN dbo.users u
    WHERE r.number = N'101' AND u.email = N'm.kurgansky@spacebook.ru';
    ROLLBACK TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    PRINT N'OK, ошибка перехвачена: ' + ERROR_MESSAGE();
END CATCH;
GO

PRINT N'--- 6. Проверка: стык интервалов [10:00;11:00) и [11:00;12:00) разрешён ---';
BEGIN TRANSACTION;
INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees)
SELECT r.room_id, u.user_id, 1,
       DATEADD(HOUR, 11, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
       DATEADD(HOUR, 12, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
       N'Стык интервалов', 2
FROM dbo.rooms r CROSS JOIN dbo.users u
WHERE r.number = N'О-2' AND u.email = N'm.kurgansky@spacebook.ru';
PRINT N'OK: бронь на стыке создана, конфликта нет.';
ROLLBACK TRANSACTION;
GO

PRINT N'--- 7. Отмена брони освобождает интервал ---';
BEGIN TRANSACTION;
UPDATE dbo.bookings
SET status_id = 2, cancelled_at = SYSDATETIME(), cancel_reason = N'Тест'
WHERE booking_id = (SELECT TOP (1) booking_id FROM dbo.bookings WHERE status_id = 1 ORDER BY booking_id);
INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees)
SELECT room_id, user_id, 1, starts_at, ends_at, N'Бронь после отмены', 2
FROM dbo.bookings
WHERE status_id = 2 AND cancel_reason = N'Тест';
PRINT N'OK: интервал отменённой брони снова доступен.';
ROLLBACK TRANSACTION;
GO

PRINT N'--- 8. Проверка: у сотрудника нет двух пересекающихся броней (ожидается ошибка) ---';
BEGIN TRANSACTION;
-- Опорная бронь сотрудника в помещении О-1
INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees)
SELECT r.room_id, u.user_id, 1,
       DATEADD(HOUR, 20, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
       DATEADD(HOUR, 21, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
       N'Опорная бронь', 2
FROM dbo.rooms r CROSS JOIN dbo.users u
WHERE r.number = N'О-1' AND u.email = N'm.kurgansky@spacebook.ru';

BEGIN TRY
    -- Попытка занять то же время в другом помещении тем же сотрудником
    INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees)
    SELECT r.room_id, u.user_id, 1,
           DATEADD(HOUR, 20, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
           DATEADD(HOUR, 21, CAST(CAST(GETDATE() AS DATE) AS DATETIME2(0))),
           N'Вторая бронь', 2
    FROM dbo.rooms r CROSS JOIN dbo.users u
    WHERE r.number = N'О-2' AND u.email = N'm.kurgansky@spacebook.ru';

    PRINT N'ОШИБКА: конфликт броней сотрудника не обнаружен.';
    ROLLBACK TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    PRINT N'OK, ошибка перехвачена: ' + ERROR_MESSAGE();
END CATCH;
GO
