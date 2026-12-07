# Контракты взаимодействия


# 9. Основные DTO проекта

Для передачи данных между слоями и модулями создаются DTO.

## 9.1. ClassroomDto

```csharp
public record ClassroomDto(
    Guid Id,
    string Name,
    string Building,
    int Capacity,
    string Type,
    string Status
);
```

---

## 9.2. CreateBookingRequest

```csharp
public record CreateBookingRequest(
    Guid UserId,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime,
    string Purpose
);
```

---

## 9.3. BookingDto

```csharp
public record BookingDto(
    Guid Id,
    Guid UserId,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime,
    string Purpose,
    string Status
);
```

---

## 9.4. CheckAvailabilityRequest

```csharp
public record CheckAvailabilityRequest(
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime
);
```

---

## 9.5. CheckAvailabilityResult

```csharp
public record CheckAvailabilityResult(
    bool IsAvailable,
    string? ErrorCode
);
```

---

## 9.6. ApproveBookingRequest

```csharp
public record ApproveBookingRequest(
    Guid BookingId,
    Guid AdminId
);
```

---

## 9.7. ReserveSlotRequest

```csharp
public record ReserveSlotRequest(
    Guid BookingId,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime
);
```

---

## 9.8. ScheduleSlotDto

```csharp
public record ScheduleSlotDto(
    Guid Id,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime,
    string Status
);
```

---

## 9.9. UserDto

```csharp
public record UserDto(
    Guid Id,
    string FullName,
    string Email,
    string Role
);
```

## 9.10. ReleaseSlotRequest

```csharp
public record ReleaseSlotRequest(
    Guid BookingId,
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime
);
```

## 9.11. ReleaseSlotResult

```csharp
public record ReleaseSlotResult(
    bool Success,
    string? ErrorCode
);
```

---

## 10. Описание API

Клиентское приложение взаимодействует с системой через HTTP API.

Предполагаются следующие основные точки входа.

| Метод | Адрес | Назначение |
|---|---|---|
| `GET` | `/api/classrooms` | Получение списка аудиторий |
| `GET` | `/api/classrooms/{id}` | Получение информации об аудитории |
| `GET` | `/api/classrooms/{id}/schedule` | Получение расписания аудитории |
| `POST` | `/api/bookings` | Создание заявки на бронирование |
| `GET` | `/api/bookings/{id}` | Получение заявки |
| `GET` | `/api/bookings/user/{userId}` | Получение заявок пользователя |
| `POST` | `/api/bookings/{id}/approve` | Подтверждение заявки (админ) |
| `POST` | `/api/bookings/{id}/reject` | Отклонение заявки (админ) |
| `POST` | `/api/bookings/{id}/cancel` | Отмена бронирования |
| `GET` | `/api/users/{id}` | Получение данных пользователя |

Контракт API на последующих этапах может быть дополнительно описан средствами OpenAPI.

# 11. Протокол взаимодействия № 1  
## Проверка доступности аудитории и предотвращение конфликтов расписания

### 11.1. Инициатор и получатель

**Инициатор:**

```text
BookingModule
```

**Получатель:**

```text
ScheduleModule
```

---

### 11.2. Назначение

Протокол используется при создании заявки на бронирование. Перед сохранением заявки необходимо убедиться, что выбранная аудитория свободна на указанный временной интервал и конфликт расписания отсутствует.

---

### 11.3. Механизм вызова

Асинхронный вызов через интерфейс C#:

```csharp
IScheduleConflictService
```

Зависимость передается через механизм Dependency Injection.

---

### 11.4. Точка входа

```csharp
Task<CheckAvailabilityResult> CheckAvailabilityAsync(
    CheckAvailabilityRequest request,
    CancellationToken cancellationToken);
```

---

### 11.5. Формат запроса

```json
{
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-10-01T09:00:00",
  "endTime": "2026-10-01T10:30:00"
}
```

---

### 11.6. Успешный ответ

```json
{
  "isAvailable": true,
  "errorCode": null
}
```

---

### 11.7. Ошибки

Возможные ошибки:

| Код | Описание |
|---|---|
| `CLASSROOM_NOT_FOUND` | Аудитория не существует |
| `SCHEDULE_CONFLICT` | Аудитория занята на выбранный интервал |
| `INVALID_TIME_INTERVAL` | Некорректный временной интервал (конец раньше начала) |
| `CLASSROOM_UNAVAILABLE` | Аудитория недоступна (ремонт, обслуживание) |

Пример:

```json
{
  "isAvailable": false,
  "errorCode": "SCHEDULE_CONFLICT"
}
```

---

### 11.8. Таймаут

Операция должна завершиться не более чем за:

```text
3 секунды
```

При отмене запроса используется `CancellationToken`.

---

### 11.9. Повторная отправка

Автоматический повтор операции проверки не выполняется.
Причина: повторный вызов может вернуть иной результат, если за время между вызовами расписание изменилось. 

Повтор выполняется только при явной необходимости с повторной проверкой результата.

---

### 11.10. Аутентификация

Дополнительная аутентификация между модулями не выполняется, поскольку они работают внутри одного серверного приложения.

Проверка прав пользователя выполняется на уровне API.

---

### 11.11. Версия контракта

```text
ScheduleConflictContract v1
```

---

### 11.12. Пример обмена

```mermaid
sequenceDiagram
    participant B as BookingModule
    participant S as ScheduleModule
    B->>S: CheckAvailabilityAsync(...)
    S->>S: Проверка существования аудитории
    S->>S: Проверка пересечения интервалов
    S->>S: Проверка состояния аудитории
    S-->>B: CheckAvailabilityResult
```

При отсутствии конфликта `BookingModule` продолжает создание заявки.

При ошибке `SCHEDULE_CONFLICT` заявка не создаётся, пользователю возвращается информация о конфликте.

---

# 12. Протокол взаимодействия № 2  
## Подтверждение заявки на бронирование администратором

### 12.1. Инициатор и получатель

**Инициатор:**

```text
BookingModule
```

**Получатель:**

```text
ScheduleModule
```

---

### 12.2. Назначение

После того как администратор подтверждает заявку на бронирование, необходимо зарезервировать временной слот в расписании аудитории, чтобы предотвратить бронирование этого же интервала другими пользователями.

---

### 12.3. Механизм вызова

Асинхронный вызов через интерфейс:

```csharp
IScheduleReservationService
```

---

### 12.4. Точка входа

```csharp
Task<ScheduleSlotDto> ReserveSlotAsync(
    ReserveSlotRequest request,
    CancellationToken cancellationToken);
```

---

### 12.5. Формат запроса

```json
{
  "bookingId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-10-01T09:00:00",
  "endTime": "2026-10-01T10:30:00"
}
```

---

### 12.6. Успешный ответ

```json
{
  "id": "d290f1ee-6c54-4b01-90e6-d701748f0851",
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-10-01T09:00:00",
  "endTime": "2026-10-01T10:30:00",
  "status": "Booked"
}
```

---

### 12.7. Ошибки

| Код | Описание |
|---|---|
| `BOOKING_NOT_FOUND` | Заявка не существует |
| `SLOT_ALREADY_RESERVED` | Слот уже зарезервирован другой заявкой |
| `INVALID_TIME_INTERVAL` | Некорректный временной интервал |
| `CLASSROOM_NOT_FOUND` | Аудитория не найдена |

Пример ошибки:

```json
{
  "errorCode": "SLOT_ALREADY_RESERVED"
}
```

---

### 12.8. Таймаут

Максимальное ожидаемое время выполнения:

```text
3 секунды
```

---

### 12.9. Повторная отправка

Повторный запрос допускается только после проверки того, что слот для данной заявки ещё не зарезервирован. 

`BookingId` используется для предотвращения создания нескольких резервирований по одной заявке.

---

### 12.10. Аутентификация

Внутренняя аутентификация между модулями не требуется. 

Доступ к операции подтверждения заявки предварительно проверяется на уровне API (проверка роли Admin).

---

### 12.11. Версия контракта

```text
ScheduleReservationContract v1
```

---

### 12.12. Пример обмена

```mermaid
sequenceDiagram
    participant B as BookingModule
    participant S as ScheduleModule
    B->>S: ReserveSlotAsync(...)
    S->>S: Проверка данных
    S->>S: Проверка доступности слота
    S->>S: Создание записи в расписании
    S-->>B: ScheduleSlotDto
```

---

## 13. Протокол взаимодействия № 3
Освобождение временного слота при отмене бронирования

### 13.1. Инициатор и получатель

Инициатор:

BookingModule

Получатель:

ScheduleModule

### 13.2. Назначение

Протокол используется при отмене заявки пользователем до подтверждения и при отмене подтверждённого бронирования администратором. Необходимо освободить временной слот аудитории, чтобы интервал снова стал доступен для бронирования.

### 13.3. Механизм вызова

Асинхронный вызов через интерфейс C#:

`IScheduleReleaseService`

Зависимость передаётся через механизм Dependency Injection.

### 13.4. Точка входа

```csharp
Task<ReleaseSlotResult> ReleaseSlotAsync(
    ReleaseSlotRequest request,
    CancellationToken cancellationToken);
```

### 13.5. Формат запроса

```json
{
  "bookingId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "classroomId": "a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f",
  "startTime": "2026-10-01T09:00:00",
  "endTime": "2026-10-01T10:30:00"
}
```

### 13.6. Успешный ответ

```json
{
  "success": true,
  "errorCode": null
}
```

### 13.7. Ошибки

| Код | Описание |
| --- | --- |
| BOOKING_NOT_FOUND | Заявка не существует |
| SLOT_NOT_RESERVED | Слот не зарезервирован для данной заявки |
| INVALID_TIME_INTERVAL | Некорректный временной интервал |
| CLASSROOM_NOT_FOUND | Аудитория не найдена |

Пример:

```json
{
  "success": false,
  "errorCode": "SLOT_NOT_RESERVED"
}
```

### 13.8. Таймаут

Операция должна завершиться не более чем за:

3 секунды

При отмене запроса используется `CancellationToken`.

### 13.9. Повторная отправка

Операция идемпотентна по `BookingId`.

Повторный вызов после успешного освобождения слота возвращает:

```json
{
  "success": true,
  "errorCode": null
}
```

Автоматический повтор не требуется при ошибке `SLOT_NOT_RESERVED`, если заявка уже отменена ранее.

### 13.10. Аутентификация

Дополнительная аутентификация между модулями не выполняется, поскольку они работают внутри одного серверного приложения.

Проверка прав пользователя выполняется на уровне API:
- владелец заявки может отменить свою заявку до подтверждения;
- администратор может отменить подтверждённое бронирование.

### 13.11. Версия контракта

ScheduleReleaseContract v1

### 13.12. Пример обмена

```mermaid
sequenceDiagram
    participant B as BookingModule
    participant S as ScheduleModule
    B->>S: ReleaseSlotAsync(...)
    S->>S: Проверка существования заявки
    S->>S: Проверка зарезервированного слота
    S->>S: Освобождение временного интервала
    S-->>B: ReleaseSlotResult
```

При успешном освобождении слота `BookingModule` устанавливает статус заявки `Cancelled`.

При ошибке `SLOT_NOT_RESERVED` модуль проверяет, не была ли заявка уже отменена ранее. Если слот не принадлежит данной заявке, операция завершается ошибкой.

## 14. Интерфейсы служб контрактов

### 14.1. Контракт проверки доступности расписания

```csharp
public interface IScheduleConflictService
{
    Task<CheckAvailabilityResult> CheckAvailabilityAsync(
        CheckAvailabilityRequest request,
        CancellationToken cancellationToken = default);
}
```

### 14.2. Контракт резервирования временного слота

```csharp
public interface IScheduleReservationService
{
    Task<ScheduleSlotDto> ReserveSlotAsync(
        ReserveSlotRequest request,
        CancellationToken cancellationToken = default);
}
```

### 14.3. Контракт освобождения временного слота

```csharp
public interface IScheduleReleaseService
{
    Task<ReleaseSlotResult> ReleaseSlotAsync(
        ReleaseSlotRequest request,
        CancellationToken cancellationToken = default);
}
```

### 14.4. Контракт модуля бронирования

```csharp
public interface IBookingService
{
    Task<BookingDto> CreateBookingAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingDto> ApproveBookingAsync(
        ApproveBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingDto> CancelBookingAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);
}
```

### 14.5. Исключение контракта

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

---

## 15. Контракты, добавленные при разработке приложения

### 15.1. Дополнительные модели

```csharp
public record ClassroomFilter(string? Building = null, string? Type = null, int? MinCapacity = null, string? Status = null);
public record CreateClassroomRequest(string Name, string Building, int Capacity, string Type);
public record UpdateClassroomRequest(string Name, string Building, int Capacity, string Type);
public record UpdateClassroomStatusRequest(string Status);
public record CreateUserRequest(string FullName, string Email, string Role, string Password);
public record RejectBookingRequest(Guid BookingId, Guid AdminId);
```

### 15.2. Интерфейсы модулей

```csharp
public interface IClassroomService
{
    Task<IReadOnlyList<ClassroomDto>> GetClassroomsAsync(ClassroomFilter? filter = null, CancellationToken cancellationToken = default);
    Task<ClassroomDto?> GetClassroomAsync(Guid classroomId, CancellationToken cancellationToken = default);
    Task<ClassroomDto> CreateClassroomAsync(CreateClassroomRequest request, CancellationToken cancellationToken = default);
    Task<ClassroomDto> UpdateClassroomAsync(Guid classroomId, UpdateClassroomRequest request, CancellationToken cancellationToken = default);
    Task<ClassroomDto> SetClassroomStatusAsync(Guid classroomId, string status, CancellationToken cancellationToken = default);
}

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken cancellationToken = default);
    Task<UserDto?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
    Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken = default)
}

public interface IScheduleQueryService
{
    Task<IReadOnlyList<ScheduleSlotDto>> GetClassroomSlotsAsync(Guid classroomId, DateTime? rangeStart = null, DateTime? rangeEnd = null, CancellationToken cancellationToken = default);
}
```

### 15.3. Расширение контракта бронирования

В `IBookingService` добавлены операции чтения и отклонения:

```csharp
Task<BookingDto> GetBookingAsync(Guid bookingId, CancellationToken cancellationToken = default);
Task<IReadOnlyList<BookingDto>> GetUserBookingsAsync(Guid userId, CancellationToken cancellationToken = default);
Task<IReadOnlyList<BookingDto>> GetAllBookingsAsync(CancellationToken cancellationToken = default);
Task<BookingDto> RejectBookingAsync(RejectBookingRequest request, CancellationToken cancellationToken = default);
```

### 15.4. Коды ошибок и HTTP-ответы

Единый обработчик `ContractOperationExceptionFilter` возвращает `ProblemDetails` с полем `errorCode`.

| Код | HTTP | Причина |
|---|---|---|
| `INVALID_TIME_INTERVAL` | 400 | Конец интервала не позже начала |
| `INVALID_REQUEST` | 400 | Пустые поля, `Guid.Empty`, интервал в прошлом, дубль e-mail |
| `INVALID_BOOKING_STATUS` | 400 | Операция недопустима для текущего статуса заявки |
| `INVALID_CLASSROOM_STATUS` | 400 | Неизвестное состояние аудитории |
| `INVALID_USER_ROLE` | 400 | Неизвестная роль |
| `FORBIDDEN` | 403 | Отмена чужой заявки без роли Admin |
| `BOOKING_NOT_FOUND` | 404 | Заявка не найдена |
| `CLASSROOM_NOT_FOUND` | 404 | Аудитория не найдена |
| `USER_NOT_FOUND` | 404 | Пользователь не найден |
| `SCHEDULE_CONFLICT` | 409 | Пересечение интервалов |
| `SLOT_ALREADY_RESERVED` | 409 | Слот занят другой заявкой |
| `SLOT_NOT_RESERVED` | 409 | Слот не принадлежит заявке |
| `CLASSROOM_UNAVAILABLE` | 409 | Аудитория недоступна |
| `STORAGE_BUSY` | 503 | БД занята, повторы исчерпаны |
| неизвестный код, `INTERNAL_ERROR` | 500 | Системная ошибка, журнал уровня Error |

### 15.5. Реализованные точки входа

| Метод | Адрес | Назначение |
|---|---|---|
| `GET` | `/api/classrooms` | Каталог с фильтрами `building`, `type`, `minCapacity`, `status` |
| `GET` | `/api/classrooms/{id}` | Информация об аудитории |
| `GET` | `/api/classrooms/{id}/schedule` | Расписание занятости (`from`, `to`) |
| `POST` | `/api/classrooms` | Добавление аудитории |
| `PUT` | `/api/classrooms/{id}` | Изменение информации об аудитории |
| `PATCH` | `/api/classrooms/{id}/status` | Изменение состояния аудитории |
| `GET` | `/api/users` | Список пользователей |
| `GET` | `/api/users/{id}` | Данные пользователя |
| `POST` | `/api/users` | Регистрация пользователя |
| `POST` | `/api/bookings` | Создание заявки |
| `GET` | `/api/bookings` | Все заявки |
| `GET` | `/api/bookings/{id}` | Заявка по идентификатору |
| `GET` | `/api/bookings/user/{userId}` | История заявок пользователя |
| `POST` | `/api/bookings/{id}/approve` | Подтверждение заявки |
| `POST` | `/api/bookings/{id}/reject` | Отклонение заявки |
| `POST` | `/api/bookings/{id}/cancel` | Отмена бронирования |
| `GET` | `/openapi/v1.json` | Документ OpenAPI (публикуется только в Development) |

## 15.6. Правила времени

Все интервалы хранятся и сравниваются в UTC (`ContractTime`).
Значение со смещением приводится к UTC; значение без смещения трактуется как UTC.
Ответы API возвращают время с `DateTimeKind.Utc`.

## 15.7. Сквозной идентификатор

Каждый HTTP-запрос получает `CorrelationId` (заголовок `X-Correlation-Id`, иначе новый GUID).
Значение возвращается в ответе и попадает в область журналирования всех модулей (`docs/logging.md`).

## 15.8. Целостность межмодульных операций

Подтверждение и отмена заявки затрагивают два хранилища (Bookings и Schedule).
При сбое сохранения статуса выполняется компенсирующая операция:
освобождение слота при подтверждении и повторное резервирование при отмене.
Сбой компенсации журналируется уровнем Error; остаточный риск фиксируется в ADR-004.

## 15.9. Аутентификация и авторизация

Аутентификация выполняется через форму `/Account/Login` (e-mail и пароль, `PasswordHasher`).
Результат — защищенная cookie (8 часов, скользящее продление, `HttpOnly`, `SameSite=Lax`).

Идентификатор пользователя и роль берутся из утверждений `ClaimTypes.NameIdentifier` и `ClaimTypes.Role`.
Клиент больше не передает `isAdmin` и `AdminId` — открытый риск этапа 5 (§9) закрыт.

| Операция | Доступ |
|---|---|
| Просмотр каталога, аудитории и расписания | анонимно |
| Создание заявки, отмена своей заявки | аутентифицирован |
| Подтверждение, отклонение, отмена любой заявки | роль Admin |
| Список всех заявок | роль Admin |
| Управление аудиториями и пользователями | роль Admin |
| Смена своего пароля | аутентифицирован |

Для запросов `/api/*` вместо перенаправления на страницу входа возвращаются `401` и `403`.