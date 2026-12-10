# Контракты взаимодействия

Для передачи данных между слоями и модулями используются DTO.
Модули взаимодействуют только через публичные интерфейсы, объявленные в проекте `ClassroomBooking.Contracts`.

---

## 1. Общие соглашения

1. Все модули работают внутри одного серверного приложения.
2. Дополнительная внутренняя аутентификация между модулями не выполняется.
3. Проверка прав пользователя выполняется на уровне API.
4. Все даты и время хранятся, передаются и сравниваются в UTC.
5. Значение времени со смещением приводится к UTC.
6. Значение времени без смещения трактуется как UTC.
7. Ответы API возвращают время с `DateTimeKind.Utc`.
8. Каждый HTTP-запрос получает `CorrelationId`.
9. `CorrelationId` передаётся в заголовке `X-Correlation-Id`.
10. Если заголовок отсутствует, система создаёт новый GUID.
11. `CorrelationId` возвращается в ответе и попадает в область журналирования всех модулей.
12. Ошибки бизнес-операций передаются через `ContractOperationException`.
13. Для ошибок используется строковый код из перечня `ErrorCodes`.
14. Компенсирующие операции для подтверждения и отмены бронирования не применяются.
15. Согласованность обеспечивается общей сериализуемой транзакцией базы данных.
16. Заявка не создаётся, если интервал полностью прошёл (`EndTime <= UtcNow`): `BOOKING_EXPIRED`.
17. Максимальная длительность бронирования — 4 часа; горизонт предварительного бронирования — 30 дней (`BookingRules`).
18. При подтверждении просроченной заявки она автоматически переводится `Pending → Cancelled`, возвращается `BOOKING_EXPIRED`.
19. Диапазон `from`/`to` расписания задаётся только совместно и должен быть корректен.

---

## 2. Доменные состояния и роли

### 2.1. Статусы заявки

| Статус | Описание |
|---|---|
| `Pending` | Заявка ожидает подтверждения администратора |
| `Approved` | Заявка подтверждена администратором |
| `Rejected` | Заявка отклонена администратором |
| `Cancelled` | Заявка отменена пользователем или администратором |

### 2.2. Состояния аудитории

Эксплуатационное состояние не отражает занятость на интервал: занятость определяется слотами расписания.

| Состояние | Описание |
|---|---|
| `Available` | Доступна для бронирования |
| `Maintenance` | На обслуживании или ремонте |
| `Unavailable` | Временно недоступна |

Состояние `Reserved` исключено: бронирование одного интервала не делает аудиторию недоступной на другие даты.
Перевод в `Maintenance`/`Unavailable` запрещён при наличии слотов с `EndTime > UtcNow` (действующие и будущие бронирования); прошлые занятия не блокируют смену состояния.

### 2.3. Состояния слота расписания

| Состояние | Описание |
|---|---|
| `Free` | Свободен |
| `Pending` | Ожидает подтверждения |
| `Booked` | Забронирован подтверждённой заявкой |
| `Blocked` | Заблокирован обслуживанием или мероприятием |

### 2.4. Роли пользователей

| Роль | Описание |
|---|---|
| `Student` | Студент |
| `Teacher` | Преподаватель |
| `Admin` | Администратор |

### 2.5. Правила переходов состояний заявки

| Из статуса | В статус | Кто может выполнить |
|---|---|---|
| `Pending` | `Approved` | `Admin` |
| `Pending` | `Rejected` | `Admin` |
| `Pending` | `Cancelled` | владелец заявки или `Admin` |
| `Approved` | `Cancelled` | только `Admin` |
| `Rejected` | `-` | терминальный |
| `Cancelled` | `-` | терминальный |

### 2.6 Правила использования состояний слотов

| Состояние | Назначение |
|---|---|
| `Free` | Интервал свободен. Слот может оставаться после освобождения заявки и не учитывается как занятый. |
| `Pending` | Интервал ожидает подтверждения. В текущей версии не создаётся при создании заявки, но при развитии может учитываться как занятый. |
| `Booked` | Подтверждённое бронирование. Учитывается при поиске свободных аудиторий и блокирует интервал. |
| `Blocked` | Административная блокировка интервала. Учитывается при проверке доступности и запрещает бронирование. |

Поиск свободных аудиторий учитывает слоты Booked, Blocked и будущие Pending;
аудитория со статусом, отличным от Available, исключается из поиска свободных помещений;
разблокирование удаляет запись Blocked-слота;
блокировка не может пересекаться с занятым интервалом.

---

## 3. Основные DTO

```csharp
public record ClassroomDto(
    Guid Id,
    string Name,
    string Building,
    int Capacity,
    string Type,
    string Status,
    string Equipment);
```

`Equipment` — перечень оборудования свободным текстом (через запятую), до 512 символов;
пустое значение означает, что сведения об оборудовании не заданы.

```csharp
public record CreateBookingRequest(
    Guid UserId,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime,
    string Purpose);
```

```csharp
public record BookingDto(
    Guid Id,
    Guid UserId,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime,
    string Purpose,
    string Status);
```

```csharp
public record CheckAvailabilityRequest(
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime);
```

```csharp
public record CheckAvailabilityResult(
    bool IsAvailable,
    string? ErrorCode);
```

```csharp
public record ApproveBookingRequest(
    Guid BookingId,
    Guid AdminId);
```

```csharp
public record RejectBookingRequest(
    Guid BookingId,
    Guid AdminId);
```

```csharp
public record ReserveSlotRequest(
    Guid BookingId,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime);
```

```csharp
public record ScheduleSlotDto(
    Guid Id,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime,
    string Status);
```

```csharp
public record ReleaseSlotRequest(
    Guid BookingId,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime);
```

```csharp
public record ReleaseSlotResult(
    bool Success,
    string? ErrorCode);
```

```csharp
public record UserDto(
    Guid Id,
    string FullName,
    string Email,
    string Role);
```

---

## 4. Дополнительные DTO каталога, пользователей и администрирования

```csharp
public record ClassroomFilter(
    string? Building = null,
    string? Type = null,
    int? MinCapacity = null,
    string? Status = null,
    string? Equipment = null,
    DateTime? StartTime = null,
    DateTime? EndTime = null);
```

Правила применения фильтра:

1. `Building`, `Type`, `Status` — точное совпадение; `MinCapacity` — `Capacity >= значение`.
2. `Equipment` — поиск подстроки (`LIKE '%значение%'`).
   Регистронезависимость `LIKE` в SQLite действует только для ASCII-символов.
3. `StartTime` и `EndTime` задаются только совместно; передача одного поля — `INVALID_REQUEST`.
4. Если интервал задан и некорректен — `INVALID_TIME_INTERVAL`.
5. При заданном интервале возвращаются только аудитории в состоянии `Available`,
   у которых нет слотов `Booked`, `Blocked` или `Pending`, пересекающихся с интервалом.
6. Все фильтры применяются совместно (логическое «И»).

```csharp
public record CreateClassroomRequest(
    string Name,
    string Building,
    int Capacity,
    string Type,
    string? Equipment = null);
```

```csharp
public record UpdateClassroomRequest(
    string Name,
    string Building,
    int Capacity,
    string Type,
    string? Equipment = null);
```

`Equipment = null` при изменении аудитории означает очистку сведений об оборудовании.

```csharp
public record UpdateClassroomStatusRequest(string Status);
```

```csharp
public record CreateUserRequest(
    string FullName,
    string Email,
    string Role,
    string Password);
```

```csharp
public record BlockSlotRequest(
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime);
```

```csharp
public record UnblockSlotRequest(Guid SlotId);
```

`ClassroomId` в `BlockSlotRequest` берётся из маршрута HTTP-запроса;
значение в теле запроса игнорируется.

---

## 5. HTTP API

Клиентское приложение взаимодействует с системой через HTTP API.

| Метод | Адрес | Назначение |
|---|---|---|
| `GET` | `/api/classrooms` | Каталог аудиторий с фильтрами |
| `GET` | `/api/classrooms/{id}` | Получение информации об аудитории |
| `GET` | `/api/classrooms/{id}/schedule` | Расписание занятости аудитории |
| `POST` | `/api/classrooms` | Добавление аудитории |
| `PUT` | `/api/classrooms/{id}` | Изменение аудитории, включая оборудование |
| `PATCH` | `/api/classrooms/{id}/status` | Изменение состояния аудитории |
| `POST` | `/api/classrooms/{id}/block` | Блокировка интервала администратором |
| `POST` | `/api/classrooms/{id}/unblock` | Снятие блокировки интервала |
| `GET` | `/api/users` | Получение списка пользователей |
| `GET` | `/api/users/{id}` | Получение данных пользователя |
| `POST` | `/api/users` | Создание пользователя |
| `POST` | `/api/bookings` | Создание заявки на бронирование |
| `GET` | `/api/bookings` | Получение всех заявок |
| `GET` | `/api/bookings/{id}` | Получение заявки по идентификатору |
| `GET` | `/api/bookings/user/{userId}` | Получение заявок пользователя |
| `POST` | `/api/bookings/{id}/approve` | Подтверждение заявки |
| `POST` | `/api/bookings/{id}/reject` | Отклонение заявки |
| `POST` | `/api/bookings/{id}/cancel` | Отмена бронирования |
| `GET` | `/openapi/v1.json` | Документ OpenAPI, публикуется только в Development |

Параметры запроса `GET /api/classrooms`:

| Параметр | Тип | Назначение |
|---|---|---|
| `building` | строка | Здание (точное совпадение) |
| `type` | строка | Тип аудитории |
| `minCapacity` | целое | Минимальная вместимость |
| `status` | строка | Состояние аудитории |
| `equipment` | строка | Подстрока в перечне оборудования |
| `from` | дата-время | Начало интервала поиска свободных аудиторий |
| `to` | дата-время | Конец интервала; передаётся только вместе с `from` |

Пример поиска свободной аудитории с проектором:

```text
GET /api/classrooms?from=2026-12-11T09:00:00Z&to=2026-12-11T10:30:00Z&equipment=HDMI
```

Параметры `from` и `to` у `GET /api/classrooms/{id}/schedule` ограничивают выдачу расписания
и не влияют на состояние аудитории.

---

## 6. Правила доступа

| Операция | Доступ |
|---|---|
| Просмотр каталога, аудитории и расписания | Анонимно |
| Создание заявки | Аутентифицирован |
| Отмена своей заявки до подтверждения | Аутентифицирован |
| Отмена подтверждённого бронирования | Роль `Admin` |
| Подтверждение заявки | Роль `Admin` |
| Отклонение заявки | Роль `Admin` |
| Просмотр всех заявок | Роль `Admin` |
| Управление аудиториями | Роль `Admin` |
| Управление пользователями | Роль `Admin` |
| Смена своего пароля | Аутентифицирован |
| Поиск свободных аудиторий на интервал | Анонимно |
| Блокировка интервала аудитории | Роль `Admin` |
| Снятие блокировки интервала | Роль `Admin` |

Для запросов `/api/*` вместо перенаправления на страницу входа возвращаются:

| Состояние | Код HTTP |
|---|---:|
| Пользователь не аутентифицирован | `401` |
| Недостаточно прав | `403` |

Клиент больше не передаёт `isAdmin` или `AdminId`.
Идентификатор пользователя и роль берутся из утверждений аутентификации.

---

## 7. Протокол проверки доступности аудитории

**Инициатор:**

```text
BookingModule
```

**Получатель:**

```text
ScheduleModule
```

Протокол используется при создании заявки на бронирование.
Перед сохранением заявки необходимо убедиться, что выбранная аудитория свободна на указанный временной интервал и конфликт расписания отсутствует.

### 7.1. Интерфейс

```csharp
IScheduleConflictService
```

Зависимость передаётся через механизм Dependency Injection.

```csharp
Task<CheckAvailabilityResult> CheckAvailabilityAsync(
    CheckAvailabilityRequest request,
    CancellationToken cancellationToken = default);
```

### 7.2. Пример запроса

```json
{
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-10-01T09:00:00",
  "endTime": "2026-10-01T10:30:00"
}
```

### 7.3. Пример успешного ответа

```json
{
  "isAvailable": true,
  "errorCode": null
}
```

### 7.4. Возможные ошибки

| Код | Описание |
|---|---|
| `CLASSROOM_NOT_FOUND` | Аудитория не существует |
| `SCHEDULE_CONFLICT` | Аудитория занята на выбранный интервал |
| `INVALID_TIME_INTERVAL` | Некорректный временной интервал |
| `CLASSROOM_UNAVAILABLE` | Аудитория недоступна |
| `STORAGE_BUSY` | База данных занята, повторы исчерпаны |
| `INTERNAL_ERROR` | Системная ошибка |
| `CONCURRENCY_CONFLICT` | Заявка или связанный объект изменены параллельно |

Пример ошибки:

```json
{
  "isAvailable": false,
  "errorCode": "SCHEDULE_CONFLICT"
}
```

### 7.5. Таймаут

Операция должна завершиться не более чем за:

```text
3 секунды
```

При отмене запроса используется `CancellationToken`.

### 7.6. Повторы

Автоматический повтор операции проверки не выполняется.

Причина: повторный вызов может вернуть иной результат, если за время между вызовами расписание изменилось.

Повтор выполняется только при явной необходимости с повторной проверкой результата.

### 7.7. Версия контракта

```text
ScheduleConflictContract v1
```

### 7.8. Схема обмена

```mermaid
sequenceDiagram
    participant B as BookingModule
    participant S as ScheduleModule

    B->>S: CheckAvailabilityAsync(...)
    S->>S: Проверка корректности интервала
    S->>S: Проверка пересечения интервалов
    S-->>B: CheckAvailabilityResult
```

При отсутствии конфликта `BookingModule` продолжает создание заявки.
При ошибке `SCHEDULE_CONFLICT` заявка не создаётся, пользователю возвращается информация о конфликте.

---

## 8. Протокол резервирования временного слота

**Инициатор:**

```text
BookingModule
```

**Получатель:**

```text
ScheduleModule
```

После того как администратор подтверждает заявку на бронирование, необходимо зарезервировать временной слот в расписании аудитории, чтобы предотвратить бронирование этого же интервала другими пользователями.

### 8.1. Интерфейс

```csharp
IScheduleReservationService
```

```csharp
Task<ScheduleSlotDto> ReserveSlotAsync(
    ReserveSlotRequest request,
    DbTransaction? transaction = null,
    CancellationToken cancellationToken = default);
```

Параметр `transaction` позволяет выполнить резервирование во внешней транзакции базы данных.

Если `transaction` равен `null`, операция выполняется автономно.

Если `transaction` передан, `ScheduleModule`:

1. использует общее соединение базы данных;
2. участвует во внешней транзакции;
3. не выполняет собственную независимую транзакцию;
4. не выполняет собственный `Commit`;
5. ожидает фиксации или отката внешней транзакции от `BookingModule`.

### 8.2. Пример запроса

```json
{
  "bookingId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-10-01T09:00:00",
  "endTime": "2026-10-01T10:30:00"
}
```

### 8.3. Пример успешного ответа

```json
{
  "id": "d290f1ee-6c54-4b01-90e6-d701748f0851",
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-10-01T09:00:00",
  "endTime": "2026-10-01T10:30:00",
  "status": "Booked"
}
```

### 8.4. Возможные ошибки

| Код | Описание |
|---|---|
| `INVALID_REQUEST` | Пустой `BookingId` или `ClassroomId` |
| `INVALID_TIME_INTERVAL` | Некорректный временной интервал |
| `SLOT_ALREADY_RESERVED` | Слот уже зарезервирован другой заявкой либо заявка уже имеет слот с другим интервалом |
| `STORAGE_BUSY` | База данных занята, повторы исчерпаны |
| `INTERNAL_ERROR` | Системная ошибка |

Пример ошибки:

```json
{
  "errorCode": "SLOT_ALREADY_RESERVED"
}
```

### 8.5. Идемпотентность

`BookingId` используется для предотвращения создания нескольких резервирований по одной заявке.

Повторный запрос допускается только после проверки того, что слот для данной заявки ещё не зарезервирован.

Если для заявки уже существует слот с тем же интервалом и статусом `Booked`, операция возвращает существующий слот.

### 8.6. Таймаут

Максимальное ожидаемое время выполнения:

```text
3 секунды
```

### 8.7. Повторы

Для автономной операции допускаются повторные попытки при ошибке `SQLITE_BUSY` или `SQLITE_LOCKED`.

Для операции во внешней транзакции автоматические повторы не выполняются.
Сбой приводит к откату внешней транзакции.

### 8.8. Аутентификация

Внутренняя аутентификация между модулями не требуется.

Доступ к операции подтверждения заявки предварительно проверяется на уровне API.

### 8.9. Версия контракта

```text
ScheduleReservationContract v1
```

### 8.10. Схема обмена

```mermaid
sequenceDiagram
    participant B as BookingModule
    participant S as ScheduleModule

    B->>S: ReserveSlotAsync(...)
    S->>S: Проверка данных
    S->>S: Проверка доступности слота
    S->>S: Создание или восстановление записи в расписании
    S-->>B: ScheduleSlotDto
```

---

## 9. Протокол освобождения временного слота

**Инициатор:**

```text
BookingModule
```

**Получатель:**

```text
ScheduleModule
```

Протокол используется при отмене заявки пользователем до подтверждения и при отмене подтверждённого бронирования администратором.

Необходимо освободить временной слот аудитории, чтобы интервал снова стал доступен для бронирования.

### 9.1. Интерфейс

```csharp
IScheduleReleaseService
```

```csharp
Task<ReleaseSlotResult> ReleaseSlotAsync(
    ReleaseSlotRequest request,
    DbTransaction? transaction = null,
    CancellationToken cancellationToken = default);
```

Параметр `transaction` позволяет выполнить освобождение слота во внешней транзакции базы данных.

Если `transaction` равен `null`, операция выполняется автономно.

Если `transaction` передан, `ScheduleModule`:

1. использует общее соединение базы данных;
2. участвует во внешней транзакции;
3. не выполняет собственную независимую транзакцию;
4. не выполняет собственный `Commit`;
5. ожидает фиксации или отката внешней транзакции от `BookingModule`.

### 9.2. Пример запроса

```json
{
  "bookingId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-10-01T09:00:00",
  "endTime": "2026-10-01T10:30:00"
}
```

### 9.3. Пример успешного ответа

```json
{
  "success": true,
  "errorCode": null
}
```

### 9.4. Возможные ошибки

| Код | Описание |
|---|---|
| `INVALID_TIME_INTERVAL` | Некорректный временной интервал |
| `SLOT_NOT_RESERVED` | Слот не соответствует заявке при автономном вызове |
| `STORAGE_BUSY` | База данных занята, повторы исчерпаны |
| `INTERNAL_ERROR` | Системная ошибка |

Пример ошибки:

```json
{
  "success": false,
  "errorCode": "SLOT_NOT_RESERVED"
}
```

### 9.5. Идемпотентность

Операция идемпотентна по `BookingId`.

Повторный вызов после успешного освобождения слота возвращает:

```json
{
  "success": true,
  "errorCode": null
}
```

Если слот отсутствует, операция считается успешной.
Интервал в этом случае уже считается свободным.

Если слот уже имеет статус `Free`, операция считается успешной.

### 9.6. Проверка соответствия интервала

При освобождении слота выполняется проверка соответствия временного интервала.

Если интервал слота не совпадает с интервалом заявки:

1. при автономном вызове операция возвращает `SLOT_NOT_RESERVED`;
2. при вызове во внешней транзакции отмены бронирования слот освобождается по `BookingId`;
3. расхождение журналируется уровнем `Error`.

Это позволяет завершить отмену подтверждённого бронирования без остаточного занятого слота.

### 9.7. Таймаут

Операция должна завершиться не более чем за:

```text
3 секунды
```

При отмене запроса используется `CancellationToken`.

### 9.8. Повторы

Автоматический повтор не требуется при ошибке `SLOT_NOT_RESERVED`, если заявка уже отменена ранее.

Для автономной операции допускаются повторные попытки при ошибке `SQLITE_BUSY` или `SQLITE_LOCKED`.

Для операции во внешней транзакции автоматические повторы не выполняются.
Сбой приводит к откату внешней транзакции.

### 9.9. Аутентификация

Дополнительная аутентификация между модулями не выполняется, поскольку они работают внутри одного серверного приложения.

Проверка прав пользователя выполняется на уровне API:

- владелец заявки может отменить свою заявку до подтверждения;
- администратор может отменить подтверждённое бронирование.

### 9.10. Версия контракта

```text
ScheduleReleaseContract v1
```

### 9.11. Схема обмена

```mermaid
sequenceDiagram
    participant B as BookingModule
    participant S as ScheduleModule

    B->>S: ReleaseSlotAsync(...)
    S->>S: Поиск слота по BookingId
    S->>S: Проверка состояния слота
    S->>S: Проверка соответствия интервала
    S->>S: Освобождение временного интервала
    S-->>B: ReleaseSlotResult
```

При успешном освобождении слота `BookingModule` устанавливает статус заявки `Cancelled`.

---

## 10. Интерфейсы служб контрактов

```csharp
public interface IScheduleConflictService
{
    Task<CheckAvailabilityResult> CheckAvailabilityAsync(
        CheckAvailabilityRequest request,
        CancellationToken cancellationToken = default);
}
```

```csharp
public interface IScheduleReservationService
{
    Task<ScheduleSlotDto> ReserveSlotAsync(
        ReserveSlotRequest request,
        DbTransaction? transaction = null,
        CancellationToken cancellationToken = default);
}
```

```csharp
public interface IScheduleReleaseService
{
    Task<ReleaseSlotResult> ReleaseSlotAsync(
        ReleaseSlotRequest request,
        DbTransaction? transaction = null,
        CancellationToken cancellationToken = default);
}
```

```csharp
public interface IScheduleQueryService
{
    Task<IReadOnlyList<ScheduleSlotDto>> GetClassroomSlotsAsync(
        Guid classroomId,
        DateTime? rangeStart = null,
        DateTime? rangeEnd = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Guid>> GetBusyClassroomIdsAsync(
        DateTime startTime,
        DateTime endTime,
        CancellationToken cancellationToken = default);

    Task<bool> HasActiveSlotsAsync(
        Guid classroomId,
        DateTime moment,
        CancellationToken cancellationToken = default);
}
```

```csharp
public interface IScheduleBlockService
{
    Task<ScheduleSlotDto> BlockSlotAsync(
        BlockSlotRequest request,
        CancellationToken cancellationToken = default);

    Task UnblockSlotAsync(
        Guid classroomId,
        Guid slotId,
        CancellationToken cancellationToken = default);
}
```

```csharp
public interface IBookingService
{
    Task<BookingDto> CreateBookingAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingDto> ApproveBookingAsync(
        ApproveBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingDto> RejectBookingAsync(
        RejectBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingDto> CancelBookingAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<BookingDto> GetBookingAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookingDto>> GetUserBookingsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookingDto>> GetAllBookingsAsync(
        CancellationToken cancellationToken = default);
}
```

```csharp
public interface IClassroomService
{
    Task<IReadOnlyList<ClassroomDto>> GetClassroomsAsync(
        ClassroomFilter? filter = null,
        CancellationToken cancellationToken = default);

    Task<ClassroomDto?> GetClassroomAsync(
        Guid classroomId,
        CancellationToken cancellationToken = default);

    Task<ClassroomDto> CreateClassroomAsync(
        CreateClassroomRequest request,
        CancellationToken cancellationToken = default);

    Task<ClassroomDto> UpdateClassroomAsync(
        Guid classroomId,
        UpdateClassroomRequest request,
        CancellationToken cancellationToken = default);

    Task<ClassroomDto> SetClassroomStatusAsync(
        Guid classroomId,
        string status,
        CancellationToken cancellationToken = default);
}
```

```csharp
public interface IUserService
{
    Task<IReadOnlyList<UserDto>> GetUsersAsync(
        CancellationToken cancellationToken = default);

    Task<UserDto?> GetUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<UserDto> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default);
}
```

```csharp
public interface IAuthService
{
    Task<UserDto?> AuthenticateAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default);
}
```

---

## 11. Исключение нарушения контракта

```csharp
public sealed class ContractOperationException : Exception
{
    public string ErrorCode { get; }

    public ContractOperationException(string errorCode)
        : base(errorCode)
    {
        ErrorCode = errorCode;
    }

    public ContractOperationException(string errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }
}
```

Единый обработчик `ContractOperationExceptionFilter` возвращает `ProblemDetails` с полем `errorCode`.

Пример тела ошибки:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Ошибка выполнения операции",
  "status": 409,
  "detail": "SLOT_ALREADY_RESERVED",
  "errorCode": "SLOT_ALREADY_RESERVED"
}
```

---

## 12. Коды ошибок

| Код | Описание |
|---|---|
| `INVALID_TIME_INTERVAL` | Конец интервала не позже начала |
| `INVALID_REQUEST` | Пустые поля, `Guid.Empty`, некорректные данные запроса |
| `INVALID_BOOKING_STATUS` | Операция недопустима для текущего статуса заявки |
| `INVALID_CLASSROOM_STATUS` | Неизвестное состояние аудитории |
| `INVALID_USER_ROLE` | Неизвестная роль пользователя |
| `FORBIDDEN` | Операция запрещена для текущего пользователя |
| `BOOKING_NOT_FOUND` | Заявка не найдена |
| `CLASSROOM_NOT_FOUND` | Аудитория не найдена |
| `USER_NOT_FOUND` | Пользователь не найден |
| `SCHEDULE_CONFLICT` | Пересечение временных интервалов |
| `SLOT_ALREADY_RESERVED` | Слот занят другой заявкой либо заявка уже имеет слот с другим интервалом |
| `SLOT_NOT_RESERVED` | Слот не соответствует заявке |
| `CLASSROOM_UNAVAILABLE` | Аудитория недоступна |
| `STORAGE_BUSY` | База данных занята, повторы исчерпаны |
| `INTERNAL_ERROR` | Системная ошибка |
| `BOOKING_EXPIRED` | Интервал заявки полностью прошёл |
| `CLASSROOM_ALREADY_EXISTS` | Аудитория с таким названием уже есть в этом здании |

---

## 13. Сопоставление кодов ошибок с HTTP-статусами

| Код | HTTP | Причина |
|---|---:|---|
| `INVALID_TIME_INTERVAL` | `400` | Конец интервала не позже начала |
| `INVALID_REQUEST` | `400` | Пустые поля, `Guid.Empty`, некорректные данные запроса |
| `INVALID_BOOKING_STATUS` | `400` | Операция недопустима для текущего статуса заявки |
| `INVALID_CLASSROOM_STATUS` | `400` | Неизвестное состояние аудитории |
| `INVALID_USER_ROLE` | `400` | Неизвестная роль пользователя |
| `FORBIDDEN` | `403` | Отмена чужой заявки без роли `Admin` или другая запрещённая операция |
| `BOOKING_NOT_FOUND` | `404` | Заявка не найдена |
| `CLASSROOM_NOT_FOUND` | `404` | Аудитория не найдена |
| `USER_NOT_FOUND` | `404` | Пользователь не найден |
| `SCHEDULE_CONFLICT` | `409` | Пересечение интервалов |
| `SLOT_ALREADY_RESERVED` | `409` | Слот занят другой заявкой |
| `SLOT_NOT_RESERVED` | `409` | Слот не принадлежит заявке или не соответствует интервалу |
| `CLASSROOM_UNAVAILABLE` | `409` | Аудитория недоступна |
| `CONCURRENCY_CONFLICT` | `409` | Параллельное изменение данных |
| `BOOKING_EXPIRED` | `409` | Просроченный интервал при создании или подтверждении |
| `CLASSROOM_ALREADY_EXISTS` | `409` | Дублирование аудитории в здании |
| `STORAGE_BUSY` | `503` | База данных занята, повторы исчерпаны |
| `INTERNAL_ERROR` | `500` | Системная ошибка, журнал уровня `Error` |
| неизвестный код | `500` | Системная ошибка, журнал уровня `Error` |

---

## 14. Транзакционность и согласованность

Подтверждение и отмена заявки затрагивают два хранилища:

1. хранилище заявок;
2. хранилище расписания.

Для этих операций используется одна сериализуемая транзакция базы данных.

### 14.1. Подтверждение заявки

Операция `ApproveBookingAsync`:

1. проверяет права администратора;
2. открывает общее соединение с базой данных;
3. начинает транзакцию хранилища заявок;
4. передаёт объект `DbTransaction` в `ScheduleModule`;
5. выполняет резервирование слота;
6. изменяет статус заявки на `Approved`;
7. фиксирует транзакцию только после успешного выполнения обеих частей.

Если любой шаг завершается ошибкой, выполняется откат транзакции.

### 14.2. Отмена подтверждённого бронирования

Операция `CancelBookingAsync`:

1. открывает общее соединение с базой данных;
2. начинает транзакцию хранилища заявок;
3. передаёт объект `DbTransaction` в `ScheduleModule`;
4. выполняет освобождение слота;
5. изменяет статус заявки на `Cancelled`;
6. фиксирует транзакцию только после успешного выполнения обеих частей.

Если любой шаг завершается ошибкой, выполняется откат транзакции.

### 14.3. Компенсирующие операции

Компенсация для подтверждения и отмены не применяется.

При сбое выполняется откат транзакции.

### 14.4. Отмена клиентского запроса

Проверка `CancellationToken` выполняется до начала мутаций.

После начала транзакции внутренние операции используют `CancellationToken.None`.

Это предотвращает появление промежуточного состояния при отмене HTTP-запроса.

Если отмена произошла до начала транзакции, изменения не выполняются.

Если отмена или сбой произошли после начала транзакции, изменения откатываются.

### 14.5. Обработка `SLOT_NOT_RESERVED` при отмене

Если при отмене подтверждённого бронирования слот отсутствует, интервал считается свободным.

Если при освобождении обнаружено несоответствие интервала:

1. при автономном вызове возвращается `SLOT_NOT_RESERVED`;
2. при вызове во внешней транзакции отмены бронирования слот освобождается по `BookingId`;
3. расхождение журналируется уровнем `Error`.

Это позволяет завершить отмену подтверждённого бронирования и не оставить слот в состоянии `Booked`.

---

## 15. Аутентификация и авторизация

Аутентификация выполняется через форму `/Account/Login`.

Используются:

- e-mail;
- пароль;
- `PasswordHasher`.

Результат аутентификации — защищённая cookie.

Параметры cookie:

| Параметр | Значение |
|---|---|
| Срок жизни | 8 часов |
| Скользящее продление | включено |
| `HttpOnly` | включено |
| `SameSite` | `Lax` |

Идентификатор пользователя и роль берутся из утверждений:

```text
ClaimTypes.NameIdentifier
ClaimTypes.Role
```

Вне Development:

- включён HTTPS-редирект;
- включён HSTS;
- cookie имеет `SecurePolicy = Always`;
- частота обращений к странице входа ограничена политикой `login`.

Учебные пароли создаются только при запуске в Development.

В Production пароль администратора задаётся переменной окружения:

```text
Bootstrap__AdminPassword
```

При её отсутствии вход администратора невозможен.

---

## 16. Версии контрактов

| Контракт | Версия |
|---|---|
| Проверка доступности аудитории | `ScheduleConflictContract v1` |
| Резервирование временного слота | `ScheduleReservationContract v1` |
| Освобождение временного слота | `ScheduleReleaseContract v1` |
| Блокирование временного интервала | `ScheduleBlockContract v1` |

---

## 17. Протокол блокирования временного интервала

### 17.1. Инициатор и получатель

**Инициатор:** `ApiHost` (действие администратора).
**Получатель:** `ScheduleModule`.

### 17.2. Назначение

Администратор запрещает бронирование аудитории на интервал (ремонт, мероприятие),
не переводя аудиторию в состояние `Maintenance` целиком.

### 17.3. Механизм вызова

Асинхронный вызов через интерфейс `IScheduleBlockService`, внедряемый через DI.

### 17.4. Точка входа

```csharp
Task<ScheduleSlotDto> BlockSlotAsync(
    BlockSlotRequest request,
    CancellationToken cancellationToken = default);

Task UnblockSlotAsync(
    Guid classroomId,
    Guid slotId,
    CancellationToken cancellationToken = default);
```

### 17.5. Формат запроса

```json
{
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-12-11T09:00:00Z",
  "endTime": "2026-12-11T10:30:00Z"
}
```

Снятие блокировки: `POST /api/classrooms/{id}/unblock`, тело `{ "slotId": "..." }`.

### 17.6. Успешный ответ

```json
{
  "id": "d290f1ee-6c54-4b01-90e6-d701748f0851",
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-12-11T09:00:00Z",
  "endTime": "2026-12-11T10:30:00Z",
  "status": "Blocked"
}
```

Блокировка — `200 OK`; снятие блокировки — `204 No Content`.

### 17.7. Ошибки

| Код | HTTP | Условие |
|---|---:|---|
| `INVALID_REQUEST` | 400 | Пустой `ClassroomId` или `SlotId` |
| `INVALID_TIME_INTERVAL` | 400 | Конец интервала не позже начала |
| `CLASSROOM_NOT_FOUND` | 404 | Аудитория не существует |
| `SCHEDULE_CONFLICT` | 409 | Интервал пересекается с занятым слотом |
| `SLOT_NOT_RESERVED` | 409 | Слот не является блокировкой этой аудитории |
| `STORAGE_BUSY` | 503 | База данных занята, повторы исчерпаны |

### 17.8. Таймаут

```text
3 секунды
```

### 17.9. Повторы

Автономная операция повторяется при `SQLITE_BUSY` / `SQLITE_LOCKED`:
5 попыток, задержка 50 мс × номер попытки. Повтор при `SCHEDULE_CONFLICT` не выполняется.

### 17.10. Аутентификация

Внутренняя аутентификация между модулями не выполняется.
Доступ проверяется на уровне API: `[Authorize(Roles = "Admin")]`.

### 17.11. Идемпотентность и правила хранения

1. Блокировка создаёт слот `Blocked` с `BookingId = NULL`.
2. Уникальный индекс `ScheduleSlots.BookingId` фильтрованный (`BookingId IS NOT NULL`),
   поэтому блокировок одной аудитории может быть несколько.
3. Снятие блокировки удаляет запись слота.
4. Повторное снятие блокировки по тому же `SlotId` считается успешным.
5. Пересечение занятых интервалов дополнительно запрещено триггерами
   `trg_ScheduleSlots_NoOverlap_Insert` и `trg_ScheduleSlots_NoOverlap_Update`.

### 17.12. Схема обмена

```mermaid
sequenceDiagram
    participant A as ApiHost
    participant C as ClassroomModule
    participant S as ScheduleModule
    A->>C: GetClassroomAsync(id)
    C-->>A: ClassroomDto
    A->>S: BlockSlotAsync(request)
    S->>S: Проверка интервала и пересечений
    S-->>A: ScheduleSlotDto (Blocked)
    A->>S: UnblockSlotAsync(classroomId, slotId)
    S-->>A: успех (204)
```

Заблокированный интервал исключает аудиторию из поиска свободных
и приводит к отказу при создании или подтверждении заявки.