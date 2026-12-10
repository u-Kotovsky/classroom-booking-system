# 15. Тестовая стратегия

Для проекта предусматриваются три уровня проверки.

## 15.1. Модульные тесты

Модульные тесты должны проверять отдельные правила предметной области.

Примеры:

### Тест 1

Аудитория свободна на указанный интервал

**Ожидаемый результат:** Проверка возвращает `IsAvailable = true`

### Тест 2

Аудитория занята на пересекающийся интервал

**Ожидаемый результат:** Возвращается `SCHEDULE_CONFLICT`

### Тест 3

Время окончания раньше времени начала

**Ожидаемый результат:** Возвращается `INVALID_TIME_INTERVAL`

### Тест 4

Аудитория находится в состоянии Maintenance

**Ожидаемый результат:** Возвращается `CLASSROOM_UNAVAILABLE`

### Тест 5

Заявка создаётся с корректными данными

**Ожидаемый результат:** Статус заявки = Pending


### Тест 6

Подтверждение заявки администратором

**Ожидаемый результат:** Статус меняется на `Approved`, слот резервируется

### Тест 7

Отмена бронирования освобождает временной слот

**Ожидаемый результат:** `ReleaseSlotAsync` возвращает `Success = true`, слот получает статус `Free`

---

## 15.2. Интеграционные тесты

Интеграционные тесты должны проверять взаимодействие модулей.

### Сценарий 1. Успешное создание и подтверждение заявки

```mermaid
sequenceDiagram
    participant B as BookingModule
    participant S as ScheduleModule
    B->>S: Проверка доступности
    S-->>B: Результат проверки
    B->>B: Создание заявки
    B->>S: Резервирование слота
    S-->>B: Подтверждение резервирования
```

Ожидается:

- конфликт не обнаружен;
- заявка создана;
- слот зарезервирован;
- статус заявки = `Approved`.

### Сценарий 2. Конфликт расписания

Ожидается:

- проверка обнаруживает пересечение;
- заявка не создаётся;
- пользователю возвращается ошибка `SCHEDULE_CONFLICT`.


### Сценарий 3. Отмена бронирования

Ожидается:

- статус заявки меняется на `Cancelled`;
- вызывается освобождение временного слота;
- слот получает статус `Free`;
- аудитория снова доступна для бронирования.

---

## 15.3. Проверка сборки

После внесения изменений должны выполняться:

```bash
dotnet build
dotnet test
```

Критерием успешного результата является отсутствие ошибок сборки и прохождение всех автоматических тестов.

---

### 15.4. Обязательные проверки этапа 3

Модульные тесты:

- `ScheduleServiceTests.CheckAvailabilityAsync_WhenNoOverlap_ReturnsAvailable`
- `ScheduleServiceTests.CheckAvailabilityAsync_WhenEndTimeBeforeStartTime_ReturnsInvalidTimeInterval`
- `ScheduleServiceTests.CheckAvailabilityAsync_WhenSlotReserved_ReturnsScheduleConflict`

Интеграционные тесты:

- `BookingScheduleIntegrationTests.CreateBooking_WhenSlotFree_ReturnsPendingAndLogsSuccess`
- `BookingScheduleIntegrationTests.CreateBooking_WhenSlotBusy_ReturnsScheduleConflictAndLogsWarning`
- `BookingScheduleIntegrationTests.ApproveBooking_ReservesSlotAndChangesStatusToApproved`
- `BookingScheduleIntegrationTests.CancelBooking_ReleasesSlotAndChangesStatusToCancelled`
- `BookingConcurrencyIntegrationTests.ConcurrentApproveByTwoAdmins_OnlyOneSucceeds`
- `BookingConcurrencyIntegrationTests.ConcurrentApproveAndReject_OnlyOneSucceeds`
- `BookingConcurrencyIntegrationTests.ConcurrentApproveAndCancelByOwner_OnlyOneSucceeds`
- `BookingConcurrencyIntegrationTests.ConcurrentApproveOfOverlappingBookings_OnlyOneSucceeds`
- `BookingConcurrencyIntegrationTests.ConcurrentApproveAndSetMaintenance_OnlyOneSucceeds`

Требование к журналированию в тестах:

Интеграционные тесты должны подтверждать наличие записей журнала со следующими контекстными полями:

- `Operation`;
- `Result`;
- `BookingId`;
- `ClassroomId`;
- `StartTime`;
- `EndTime`;
- `ErrorCode` для отрицательных сценариев.

### 15.5. Проверки этапа разработки приложения

Модульные тесты (`ClassroomBooking.UnitTests`, 23):
- `ScheduleServiceTests` — 3; `ClassroomServiceTests` — 7;
- `UserServiceTests` — 10 (включая создание с паролем и смену пароля);
- `ContractTimeTests` — 3.

Интеграционные тесты (`ClassroomBooking.IntegrationTests`, 37):
- `BookingScheduleIntegrationTests` — 4; `BookingRulesIntegrationTests` — 12;
- `BookingConsistencyIntegrationTests` — 8; `ApiHttpTests` — 10;
- `CookieAuthHttpTests` — 3 (реальная cookie-схема без подмены).

Итог: 60 автоматических тестов, все успешны.