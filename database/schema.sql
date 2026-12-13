/* =====================================================================
   SpaceBook — бронирование помещений
   Файл schema.sql: создание базы данных и схемы
   СУБД: Microsoft SQL Server 2016 SP1 и выше
   Запуск: SSMS / sqlcmd, база создаётся автоматически.

   ВНИМАНИЕ: скрипт удаляет существующие таблицы SpaceBook и создаёт их
   заново. Для учебного стенда это нормально; на реальных данных так
   делать нельзя.
   ===================================================================== */

IF DB_ID(N'SpaceBook') IS NULL
    EXEC (N'CREATE DATABASE SpaceBook;');
GO
USE SpaceBook;
GO

/* ---------------------------------------------------------------------
   1. Удаление объектов в порядке зависимостей (повторный запуск скрипта)
   --------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.vw_bookings', N'V') IS NOT NULL DROP VIEW dbo.vw_bookings;
IF OBJECT_ID(N'dbo.sp_Report_Occupancy', N'P') IS NOT NULL DROP PROCEDURE dbo.sp_Report_Occupancy;
IF OBJECT_ID(N'dbo.trg_Bookings_Validate', N'TR') IS NOT NULL DROP TRIGGER dbo.trg_Bookings_Validate;
IF OBJECT_ID(N'dbo.room_amenities', N'U') IS NOT NULL DROP TABLE dbo.room_amenities;
IF OBJECT_ID(N'dbo.bookings', N'U') IS NOT NULL DROP TABLE dbo.bookings;
IF OBJECT_ID(N'dbo.rooms', N'U') IS NOT NULL DROP TABLE dbo.rooms;
IF OBJECT_ID(N'dbo.amenities', N'U') IS NOT NULL DROP TABLE dbo.amenities;
IF OBJECT_ID(N'dbo.booking_statuses', N'U') IS NOT NULL DROP TABLE dbo.booking_statuses;
IF OBJECT_ID(N'dbo.users', N'U') IS NOT NULL DROP TABLE dbo.users;
IF OBJECT_ID(N'dbo.buildings', N'U') IS NOT NULL DROP TABLE dbo.buildings;
GO

/* ---------------------------------------------------------------------
   2. Таблицы
   --------------------------------------------------------------------- */

-- 2.1. Здания
CREATE TABLE dbo.buildings
(
    building_id INT IDENTITY(1,1) NOT NULL,
    name        NVARCHAR(100) NOT NULL,
    address     NVARCHAR(200) NOT NULL,
    city        NVARCHAR(60)  NULL,
    floors      TINYINT       NULL,
    is_active   BIT NOT NULL CONSTRAINT df_buildings_active DEFAULT (1),

    CONSTRAINT pk_buildings PRIMARY KEY (building_id),
    CONSTRAINT uq_buildings_name UNIQUE (name),
    CONSTRAINT ck_buildings_floors CHECK (floors IS NULL OR floors BETWEEN 1 AND 100)
);
GO

-- 2.2. Помещения
CREATE TABLE dbo.rooms
(
    room_id     INT IDENTITY(1,1) NOT NULL,
    building_id INT NOT NULL,
    number      NVARCHAR(20) NOT NULL,
    name        NVARCHAR(120) NULL,
    floor       SMALLINT NULL,
    capacity    SMALLINT NOT NULL,
    room_type   NVARCHAR(40) NULL,
    hourly_rate DECIMAL(10,2) NULL,
    is_active   BIT NOT NULL CONSTRAINT df_rooms_active DEFAULT (1),

    CONSTRAINT pk_rooms PRIMARY KEY (room_id),
    CONSTRAINT fk_rooms_buildings FOREIGN KEY (building_id)
        REFERENCES dbo.buildings (building_id),
    CONSTRAINT uq_rooms_building_number UNIQUE (building_id, number),
    CONSTRAINT ck_rooms_capacity CHECK (capacity BETWEEN 1 AND 500),
    CONSTRAINT ck_rooms_rate CHECK (hourly_rate IS NULL OR hourly_rate >= 0)
);
GO

-- 2.3. Пользователи (сотрудники, оформляющие брони)
CREATE TABLE dbo.users
(
    user_id     INT IDENTITY(1,1) NOT NULL,
    full_name   NVARCHAR(150) NOT NULL,
    email       NVARCHAR(150) NOT NULL,
    phone       NVARCHAR(30)  NULL,
    department  NVARCHAR(80)  NULL,
    is_active   BIT NOT NULL CONSTRAINT df_users_active DEFAULT (1),
    created_at  DATETIME2(0) NOT NULL CONSTRAINT df_users_created DEFAULT (SYSDATETIME()),

    CONSTRAINT pk_users PRIMARY KEY (user_id),
    CONSTRAINT uq_users_email UNIQUE (email),
    CONSTRAINT ck_users_email CHECK (email LIKE N'%_@_%._%')
);
GO

-- 2.4. Справочник статусов брони
CREATE TABLE dbo.booking_statuses
(
    status_id TINYINT      NOT NULL,
    code      VARCHAR(20)  NOT NULL,
    name      NVARCHAR(50) NOT NULL,

    CONSTRAINT pk_booking_statuses PRIMARY KEY (status_id),
    CONSTRAINT uq_booking_statuses_code UNIQUE (code)
);
GO

-- 2.5. Удобства помещений (справочник для связи многие-ко-многим)
CREATE TABLE dbo.amenities
(
    amenity_id INT IDENTITY(1,1) NOT NULL,
    name       NVARCHAR(60) NOT NULL,

    CONSTRAINT pk_amenities PRIMARY KEY (amenity_id),
    CONSTRAINT uq_amenities_name UNIQUE (name)
);
GO

-- 2.6. Брони
CREATE TABLE dbo.bookings
(
    booking_id    INT IDENTITY(1,1) NOT NULL,
    room_id       INT NOT NULL,
    user_id       INT NOT NULL,
    status_id     TINYINT NOT NULL,
    starts_at     DATETIME2(0) NOT NULL,
    ends_at       DATETIME2(0) NOT NULL,
    purpose       NVARCHAR(200) NULL,
    attendees     SMALLINT NULL,
    created_at    DATETIME2(0) NOT NULL CONSTRAINT df_bookings_created DEFAULT (SYSDATETIME()),
    cancelled_at  DATETIME2(0) NULL,
    cancel_reason NVARCHAR(200) NULL,

    CONSTRAINT pk_bookings PRIMARY KEY (booking_id),
    CONSTRAINT fk_bookings_rooms FOREIGN KEY (room_id)
        REFERENCES dbo.rooms (room_id),
    CONSTRAINT fk_bookings_users FOREIGN KEY (user_id)
        REFERENCES dbo.users (user_id),
    CONSTRAINT fk_bookings_statuses FOREIGN KEY (status_id)
        REFERENCES dbo.booking_statuses (status_id),

    -- Бизнес-правило 1: окончание интервала позже начала
    CONSTRAINT ck_bookings_interval CHECK (ends_at > starts_at),

    -- Бизнес-правило 2: бронь длится от 15 минут до 8 часов
    CONSTRAINT ck_bookings_duration
        CHECK (DATEDIFF(MINUTE, starts_at, ends_at) BETWEEN 15 AND 480),

    -- Бизнес-правило 3: бронь в пределах одного дня и рабочих часов 08:00–22:00
    CONSTRAINT ck_bookings_work_hours CHECK (
        CAST(starts_at AS DATE) = CAST(ends_at AS DATE)
        AND CAST(starts_at AS TIME) >= CAST('08:00:00' AS TIME)
        AND CAST(ends_at   AS TIME) <= CAST('22:00:00' AS TIME)
    ),

    -- Бизнес-правило 4: число участников положительное
    CONSTRAINT ck_bookings_attendees CHECK (attendees IS NULL OR attendees > 0)
);
GO

-- 2.7. Связь многие-ко-многим: помещения и удобства
CREATE TABLE dbo.room_amenities
(
    room_id    INT NOT NULL,
    amenity_id INT NOT NULL,

    CONSTRAINT pk_room_amenities PRIMARY KEY (room_id, amenity_id),
    CONSTRAINT fk_room_amenities_rooms FOREIGN KEY (room_id)
        REFERENCES dbo.rooms (room_id) ON DELETE CASCADE,
    CONSTRAINT fk_room_amenities_amenities FOREIGN KEY (amenity_id)
        REFERENCES dbo.amenities (amenity_id)
);
GO

/* ---------------------------------------------------------------------
   3. Индексы
   --------------------------------------------------------------------- */
CREATE INDEX ix_bookings_room_time
    ON dbo.bookings (room_id, starts_at, ends_at)
    INCLUDE (status_id, user_id);
GO
CREATE INDEX ix_bookings_user_time
    ON dbo.bookings (user_id, starts_at, ends_at)
    INCLUDE (status_id);
GO
CREATE INDEX ix_bookings_starts_at ON dbo.bookings (starts_at);
GO
CREATE INDEX ix_rooms_building ON dbo.rooms (building_id);
GO

/* ---------------------------------------------------------------------
   4. Триггер проверки пересечений и вместимости.

   Проверка на уровне приложения (транзакция SERIALIZABLE) защищает от
   гонок, а триггер — «последний рубеж»: правило соблюдается даже при
   прямом INSERT/UPDATE из SSMS или другого клиента.
   --------------------------------------------------------------------- */
CREATE TRIGGER dbo.trg_Bookings_Validate
ON dbo.bookings
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM inserted)
        RETURN;

    -- 4.1. Участников не больше вместимости помещения
    IF EXISTS (
        SELECT 1
        FROM inserted i
        JOIN dbo.rooms r ON r.room_id = i.room_id
        JOIN dbo.booking_statuses s ON s.status_id = i.status_id
        WHERE s.code <> 'cancelled'
          AND i.attendees IS NOT NULL
          AND i.attendees > r.capacity
    )
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50002, N'Число участников превышает вместимость помещения.', 1;
    END

    -- 4.2. Интервалы активных броней одной комнаты не пересекаются
    IF EXISTS (
        SELECT 1
        FROM inserted i
        JOIN dbo.booking_statuses si ON si.status_id = i.status_id
        JOIN dbo.bookings b
             ON b.room_id = i.room_id
            AND b.booking_id <> i.booking_id
        JOIN dbo.booking_statuses sb ON sb.status_id = b.status_id
        WHERE si.code <> 'cancelled'
          AND sb.code <> 'cancelled'
          AND b.starts_at < i.ends_at
          AND b.ends_at   > i.starts_at
    )
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50001, N'Интервал пересекается с существующей бронью этой комнаты.', 1;
    END

    -- 4.3. У сотрудника нет двух пересекающихся броней
    IF EXISTS (
        SELECT 1
        FROM inserted i
        JOIN dbo.booking_statuses si ON si.status_id = i.status_id
        JOIN dbo.bookings b
             ON b.user_id = i.user_id
            AND b.booking_id <> i.booking_id
        JOIN dbo.booking_statuses sb ON sb.status_id = b.status_id
        WHERE si.code <> 'cancelled'
          AND sb.code <> 'cancelled'
          AND b.starts_at < i.ends_at
          AND b.ends_at   > i.starts_at
    )
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50003, N'У сотрудника уже есть бронь на пересекающийся интервал.', 1;
    END
END;
GO

/* ---------------------------------------------------------------------
   5. Представление для списков и календаря
   --------------------------------------------------------------------- */
CREATE VIEW dbo.vw_bookings
AS
SELECT
    b.booking_id,
    b.room_id,
    r.number          AS room_number,
    r.name            AS room_name,
    r.capacity        AS room_capacity,
    r.building_id,
    bld.name          AS building_name,
    b.user_id,
    u.full_name       AS user_name,
    u.department,
    b.status_id,
    s.code            AS status_code,
    s.name            AS status_name,
    b.starts_at,
    b.ends_at,
    b.purpose,
    b.attendees,
    b.created_at,
    b.cancelled_at,
    b.cancel_reason
FROM dbo.bookings b
JOIN dbo.rooms r            ON r.room_id = b.room_id
JOIN dbo.buildings bld      ON bld.building_id = r.building_id
JOIN dbo.users u            ON u.user_id = b.user_id
JOIN dbo.booking_statuses s ON s.status_id = b.status_id;
GO
