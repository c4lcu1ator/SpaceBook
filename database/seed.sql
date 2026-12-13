/* =====================================================================
   SpaceBook — тестовые данные
   Файл seed.sql: справочники, помещения, пользователи, брони.
   Даты броней считаются от текущей даты, чтобы календарь и отчёт
   всегда были «живыми» при демонстрации.
   ===================================================================== */
USE SpaceBook;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

/* --- Очистка (повторный запуск) --- */
DELETE FROM dbo.room_amenities;
DELETE FROM dbo.bookings;
DELETE FROM dbo.rooms;
DELETE FROM dbo.amenities;
DELETE FROM dbo.booking_statuses;
DELETE FROM dbo.users;
DELETE FROM dbo.buildings;
GO

BEGIN TRANSACTION;

/* --- Статусы --- */
INSERT INTO dbo.booking_statuses (status_id, code, name) VALUES
    (1, 'active',    N'Активна'),
    (2, 'cancelled', N'Отменена'),
    (3, 'completed', N'Завершена');

/* --- Здания --- */
INSERT INTO dbo.buildings (name, address, city, floors) VALUES
    (N'Главный корпус', N'ул. Ленина, 12',        N'Москва', 5),
    (N'Корпус Б',       N'ул. Мира, 4',           N'Москва', 3),
    (N'Коворкинг «Орбита»', N'пр-т Космонавтов, 7', N'Москва', 2);

/* --- Удобства --- */
INSERT INTO dbo.amenities (name) VALUES
    (N'Проектор'),
    (N'Видеоконференцсвязь'),
    (N'Маркерная доска'),
    (N'Флипчарт'),
    (N'Кондиционер'),
    (N'Wi-Fi');

/* --- Помещения --- */
INSERT INTO dbo.rooms (building_id, number, name, floor, capacity, room_type, hourly_rate)
SELECT b.building_id, v.number, v.name, v.floor, v.capacity, v.room_type, v.hourly_rate
FROM (VALUES
    (N'Главный корпус',      N'101', N'Переговорная «Меркурий»', 1,  8, N'Переговорная',  1200.00),
    (N'Главный корпус',      N'205', N'Конференц-зал «Сатурн»',  2, 40, N'Конференц-зал', 3500.00),
    (N'Главный корпус',      N'310', N'Коворкинг',               3, 20, N'Коворкинг',      900.00),
    (N'Главный корпус',      N'102', N'Учебный класс',           1, 25, N'Учебный',       1500.00),
    (N'Корпус Б',            N'Б-1', N'Мини-переговорная',       1,  4, N'Переговорная',   800.00),
    (N'Корпус Б',            N'Б-2', N'Зал для тренингов',       2, 30, N'Тренинг',       2200.00),
    (N'Коворкинг «Орбита»',  N'О-1', N'Студия',                  1,  6, N'Студия',        1000.00),
    (N'Коворкинг «Орбита»',  N'О-2', N'Open space',              2, 12, N'Коворкинг',      700.00)
) AS v (building, number, name, floor, capacity, room_type, hourly_rate)
JOIN dbo.buildings b ON b.name = v.building;

/* --- Удобства помещений (многие-ко-многим) --- */
INSERT INTO dbo.room_amenities (room_id, amenity_id)
SELECT r.room_id, a.amenity_id
FROM dbo.rooms r
JOIN dbo.amenities a ON
     (r.number IN (N'205')                    AND a.name IN (N'Проектор', N'Видеоконференцсвязь', N'Маркерная доска', N'Кондиционер', N'Wi-Fi'))
  OR (r.number IN (N'101', N'Б-1')            AND a.name IN (N'Маркерная доска', N'Кондиционер', N'Wi-Fi'))
  OR (r.number IN (N'310', N'О-2')            AND a.name IN (N'Wi-Fi', N'Кондиционер'))
  OR (r.number IN (N'102', N'Б-2')            AND a.name IN (N'Проектор', N'Флипчарт', N'Wi-Fi'))
  OR (r.number IN (N'О-1')                    AND a.name IN (N'Маркерная доска', N'Wi-Fi'));

/* --- Пользователи --- */
INSERT INTO dbo.users (full_name, email, phone, department) VALUES
    (N'Курганский Максим',    N'm.kurgansky@spacebook.ru', N'+7 900 100-10-01', N'Отдел разработки'),
    (N'Ермакова Валерия',     N'l.ermakova@spacebook.ru',  N'+7 900 100-10-02', N'Отдел дизайна'),
    (N'Соколинский Владимир', N'v.sokolinsky@spacebook.ru',N'+7 900 100-10-03', N'Отдел аналитики'),
    (N'Соловьев Захар',       N'z.soloviev@spacebook.ru',  N'+7 900 100-10-04', N'Отдел разработки'),
    (N'Минченко Макар',       N'm.minchenko@spacebook.ru', N'+7 900 100-10-05', N'Служба поддержки'),
    (N'Рощинина Милена',      N'm.roshchinina@spacebook.ru',N'+7 900 100-10-06',N'Отдел маркетинга'),
    (N'Дубровина Ирина',      N'i.dubrovina@spacebook.ru', N'+7 900 100-10-07', N'Бухгалтерия');

/* --- Брони, привязанные к текущей дате --- */
DECLARE @today DATE = CAST(GETDATE() AS DATE);
DECLARE @active    TINYINT = 1;
DECLARE @cancelled TINYINT = 2;
DECLARE @completed TINYINT = 3;

DECLARE @r101 INT = (SELECT room_id FROM dbo.rooms WHERE number = N'101');
DECLARE @r205 INT = (SELECT room_id FROM dbo.rooms WHERE number = N'205');
DECLARE @r310 INT = (SELECT room_id FROM dbo.rooms WHERE number = N'310');
DECLARE @r102 INT = (SELECT room_id FROM dbo.rooms WHERE number = N'102');
DECLARE @rb1  INT = (SELECT room_id FROM dbo.rooms WHERE number = N'Б-1');
DECLARE @rb2  INT = (SELECT room_id FROM dbo.rooms WHERE number = N'Б-2');
DECLARE @ro1  INT = (SELECT room_id FROM dbo.rooms WHERE number = N'О-1');
DECLARE @ro2  INT = (SELECT room_id FROM dbo.rooms WHERE number = N'О-2');

DECLARE @u1 INT = (SELECT user_id FROM dbo.users WHERE email = N'm.kurgansky@spacebook.ru');
DECLARE @u2 INT = (SELECT user_id FROM dbo.users WHERE email = N'l.ermakova@spacebook.ru');
DECLARE @u3 INT = (SELECT user_id FROM dbo.users WHERE email = N'v.sokolinsky@spacebook.ru');
DECLARE @u4 INT = (SELECT user_id FROM dbo.users WHERE email = N'z.soloviev@spacebook.ru');
DECLARE @u5 INT = (SELECT user_id FROM dbo.users WHERE email = N'm.minchenko@spacebook.ru');
DECLARE @u6 INT = (SELECT user_id FROM dbo.users WHERE email = N'm.roshchinina@spacebook.ru');

/* Прошедшие (завершённые) */
INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees) VALUES
    (@r101, @u1, @completed, DATEADD(HOUR,  9, DATEADD(DAY, -3, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 10, DATEADD(DAY, -3, CAST(@today AS DATETIME2(0)))), N'Планёрка отдела разработки', 6),
    (@r205, @u3, @completed, DATEADD(HOUR, 11, DATEADD(DAY, -3, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 13, DATEADD(DAY, -3, CAST(@today AS DATETIME2(0)))), N'Демонстрация прототипа', 25),
    (@r310, @u2, @completed, DATEADD(HOUR, 14, DATEADD(DAY, -2, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 18, DATEADD(DAY, -2, CAST(@today AS DATETIME2(0)))), N'Работа над макетами', 4),
    (@r102, @u5, @completed, DATEADD(HOUR, 10, DATEADD(DAY, -2, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 12, DATEADD(DAY, -2, CAST(@today AS DATETIME2(0)))), N'Обучение новых сотрудников', 18),
    (@rb2,  @u6, @completed, DATEADD(HOUR, 15, DATEADD(DAY, -1, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 17, DATEADD(DAY, -1, CAST(@today AS DATETIME2(0)))), N'Тренинг по продукту', 22),
    (@rb1,  @u4, @completed, DATEADD(HOUR,  9, DATEADD(DAY, -1, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 10, DATEADD(DAY, -1, CAST(@today AS DATETIME2(0)))), N'Собеседование', 3);

/* Сегодня */
INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees) VALUES
    (@r101, @u1, @active, DATEADD(HOUR,  9, CAST(@today AS DATETIME2(0))), DATEADD(HOUR, 10, CAST(@today AS DATETIME2(0))), N'Синхронизация команды', 5),
    (@r205, @u3, @active, DATEADD(HOUR, 11, CAST(@today AS DATETIME2(0))), DATEADD(HOUR, 13, CAST(@today AS DATETIME2(0))), N'Встреча с заказчиком', 20),
    (@rb1,  @u2, @active, DATEADD(HOUR, 14, CAST(@today AS DATETIME2(0))), DATEADD(HOUR, 15, CAST(@today AS DATETIME2(0))), N'Ревью дизайна', 3),
    (@r310, @u4, @active, DATEADD(HOUR, 16, CAST(@today AS DATETIME2(0))), DATEADD(HOUR, 19, CAST(@today AS DATETIME2(0))), N'Спринт-ревью', 8);

/* Завтра */
INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees) VALUES
    (@r102, @u5, @active, DATEADD(HOUR, 10, DATEADD(DAY, 1, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 12, DATEADD(DAY, 1, CAST(@today AS DATETIME2(0)))), N'Лекция по SQL', 24),
    (@r205, @u6, @active, DATEADD(HOUR, 14, DATEADD(DAY, 1, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 16, DATEADD(DAY, 1, CAST(@today AS DATETIME2(0)))), N'Презентация квартальных результатов', 30),
    (@ro1,  @u2, @active, DATEADD(HOUR, 15, DATEADD(DAY, 1, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 17, DATEADD(DAY, 1, CAST(@today AS DATETIME2(0)))), N'Съёмка промо-ролика', 4);

/* Через два дня */
INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees) VALUES
    (@rb2,  @u3, @active, DATEADD(HOUR,  9, DATEADD(DAY, 2, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 12, DATEADD(DAY, 2, CAST(@today AS DATETIME2(0)))), N'Стратегическая сессия', 28),
    (@r101, @u4, @active, DATEADD(HOUR, 13, DATEADD(DAY, 2, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 15, DATEADD(DAY, 2, CAST(@today AS DATETIME2(0)))), N'Планирование релиза', 7),
    (@ro2,  @u6, @active, DATEADD(HOUR, 16, DATEADD(DAY, 2, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 18, DATEADD(DAY, 2, CAST(@today AS DATETIME2(0)))), N'Мозговой штурм по кампании', 10);

/* Отменённые */
INSERT INTO dbo.bookings (room_id, user_id, status_id, starts_at, ends_at, purpose, attendees, cancelled_at, cancel_reason) VALUES
    (@r310, @u5, @cancelled, DATEADD(HOUR, 11, DATEADD(DAY, 1, CAST(@today AS DATETIME2(0)))), DATEADD(HOUR, 12, DATEADD(DAY, 1, CAST(@today AS DATETIME2(0)))), N'Консультация', 3, SYSDATETIME(), N'Перенесли на другую неделю'),
    (@ro1,  @u1, @cancelled, DATEADD(HOUR, 18, CAST(@today AS DATETIME2(0))), DATEADD(HOUR, 20, CAST(@today AS DATETIME2(0))), N'Вечерний созвон', 2, SYSDATETIME(), N'Отменили из-за отпуска');

COMMIT TRANSACTION;
GO

PRINT N'SpaceBook: тестовые данные загружены.';
GO

SELECT N'Здания' AS table_name, COUNT(*) AS rows_count FROM dbo.buildings
UNION ALL SELECT N'Помещения', COUNT(*) FROM dbo.rooms
UNION ALL SELECT N'Пользователи', COUNT(*) FROM dbo.users
UNION ALL SELECT N'Брони', COUNT(*) FROM dbo.bookings
UNION ALL SELECT N'Удобства', COUNT(*) FROM dbo.amenities;
GO
