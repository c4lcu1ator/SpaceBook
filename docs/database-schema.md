# Модель данных SpaceBook

## ER-диаграмма

```mermaid
erDiagram
    BUILDINGS {
        int building_id PK
        nvarchar name UK
        nvarchar address
        nvarchar city
        tinyint floors
        bit is_active
    }
    ROOMS {
        int room_id PK
        int building_id FK
        nvarchar number
        nvarchar name
        smallint floor
        smallint capacity
        nvarchar room_type
        decimal hourly_rate
        bit is_active
    }
    USERS {
        int user_id PK
        nvarchar full_name
        nvarchar email UK
        nvarchar phone
        nvarchar department
        bit is_active
        datetime2 created_at
    }
    BOOKING_STATUSES {
        tinyint status_id PK
        varchar code UK
        nvarchar name
    }
    BOOKINGS {
        int booking_id PK
        int room_id FK
        int user_id FK
        tinyint status_id FK
        datetime2 starts_at
        datetime2 ends_at
        nvarchar purpose
        smallint attendees
        datetime2 created_at
        datetime2 cancelled_at
        nvarchar cancel_reason
    }
    AMENITIES {
        int amenity_id PK
        nvarchar name UK
    }
    ROOM_AMENITIES {
        int room_id PK_FK
        int amenity_id PK_FK
    }

    BUILDINGS ||--o{ ROOMS : "1 : N"
    ROOMS ||--o{ BOOKINGS : "1 : N"
    USERS ||--o{ BOOKINGS : "1 : N"
    BOOKING_STATUSES ||--o{ BOOKINGS : "1 : N"
    ROOMS ||--o{ ROOM_AMENITIES : "1 : N"
    AMENITIES ||--o{ ROOM_AMENITIES : "1 : N"
```

## Связи

| Связь | Тип | Реализация |
|---|---|---|
| Здание → помещения | 1 : N | `rooms.building_id → buildings.building_id` |
| Помещение → брони | 1 : N | `bookings.room_id → rooms.room_id` |
| Пользователь → брони | 1 : N | `bookings.user_id → users.user_id` |
| Статус → брони | 1 : N | `bookings.status_id → booking_statuses.status_id` |
| Помещение ↔ удобства | M : N | таблица `room_amenities` с составным ключом |

## Ограничения

| Объект | Ограничение | Смысл |
|---|---|---|
| `buildings` | `ck_buildings_floors` | число этажей 1–100 |
| `rooms` | `ck_rooms_capacity` | вместимость 1–500 |
| `rooms` | `ck_rooms_rate` | тариф не отрицательный |
| `rooms` | `uq_rooms_building_number` | номер уникален в пределах здания |
| `users` | `uq_users_email` | почта уникальна |
| `bookings` | `ck_bookings_interval` | `ends_at > starts_at` |
| `bookings` | `ck_bookings_duration` | длительность 15–480 минут |
| `bookings` | `ck_bookings_work_hours` | один день, 08:00–22:00 |
| `bookings` | `ck_bookings_attendees` | участников больше нуля |
| `bookings` | `trg_Bookings_Validate` | нет пересечений активных броней комнаты и сотрудника, участники ≤ вместимости |

## Индексы

| Индекс | Назначение |
|---|---|
| `ix_bookings_room_time (room_id, starts_at, ends_at)` | поиск пересечений по помещению |
| `ix_bookings_user_time (user_id, starts_at, ends_at)` | поиск пересечений по сотруднику |
| `ix_bookings_starts_at` | выборки по периоду для списка и отчёта |
| `ix_rooms_building (building_id)` | фильтр каталога по зданию |

## Представление `vw_bookings`

Объединяет бронь, помещение, здание, сотрудника и статус. Используется в списке броней, в календаре и при расчёте свободных интервалов — приложение не дублирует `JOIN` в каждом запросе.

## Хранимая процедура `sp_Report_Occupancy`

Параметры: `@date_from DATE`, `@date_to DATE`, `@building_id INT = NULL`.

Логика:

1. Проверка порядка дат.
2. CTE `clipped` выбирает неотменённые брони, пересекающиеся с периодом, и обрезает их границами периода.
3. `LEFT JOIN` к помещениям — помещения без броней тоже попадают в отчёт с нулями.
4. Агрегаты: число броней, суммарные часы, процент занятости от 14 рабочих часов × число дней, стоимость по тарифу.

## Трактовка интервала

Все проверки используют полуоткрытый интервал `[starts_at; ends_at)`:

```sql
b.starts_at < @endsAt AND b.ends_at > @startsAt
```

Поэтому брони 10:00–11:00 и 11:00–12:00 не конфликтуют, а 10:00–11:00 и 10:30–11:30 — конфликтуют.
