# 15. Тестовая стратегия

Для проекта предусматриваются три уровня проверки.

## 15.1. Модульные тесты

Модульные тесты должны проверять отдельные правила предметной области.

Примеры:

| Сценарий | Ожидаемый результат |
|---|---|
| Аудитория свободна на интервал | IsAvailable = true |
| Аудитория занята | SCHEDULE_CONFLICT |
| Конец раньше начала | INVALID_TIME_INTERVAL |
| Аудитория в Maintenance | CLASSROOM_UNAVAILABLE |
| Заявка создана | Статус Pending |
| Подтверждение заявки | Approved, слот зарезервирован |
| Отмена освобождает слот | Success = true, слот Free |


## 15.2. Интеграционные тесты

Интеграционные тесты должны проверять взаимодействие модулей.
Ключевые сценарии:
- cозданиe → пoдтверждениe → отмена (полный цикл);
- конфликт расписания при пересечeнии;
- конкурентное подтверждение / отклонение / отмена;
- пoиск cвободныx аудиторий с учётом блокировок;
- блокирoвкa и paзблoкиpoвка интервaлa;
- доменные ограничения (длительность, горизонт, прошедшие интервалы);
- ccылочная целостноcть нa уровнe БД;
- сооkie-aутeнтификaция и aвтopизация;
- кoды ошибoк и загoловки X-Correlation-Id.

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

Модульные тесты (`ClassroomBooking.UnitTests`, 30):
- `ScheduleServiceTests` — 4; `ClassroomServiceTests` — 7;
- `UserServiceTests` — 10; `ContractTimeTests` — 3; `OrganizationTimeTests` — 6.

Интеграционные тесты (`ClassroomBooking.IntegrationTests`, 98):
- `BookingScheduleIntegrationTests` — 4; `BookingRulesIntegrationTests` — 12;
- `BookingConsistencyIntegrationTests` — 12; `BookingConcurrencyIntegrationTests` — 5;
- `ApiHttpTests` — 15; `CookieAuthHttpTests` — 6;
- `ClassroomSearchIntegrationTests` — 4; `ScheduleBlockIntegrationTests` — 4;
- `DomainLimitsIntegrationTests` — 8; `WebUiTests` — 15;
- `DatabaseIntegrityMigrationTests` — 13.

Итог: 128 автоматических тестов.

Веб-интерфейс (`WebUiTests`):
- поиск свободных аудиторий с местным временем организации и валидацией интервала;
- блокировка/разблокировка через `/Admin/Blocks`, отображение блокировок в расписании;
- однократное преобразование часового пояса в форме бронирования;
- сохранение введённых данных при ошибках бизнес-логики;
- хронологическая сортировка дней расписания;
- фильтрация заявок администратора в часовом поясе организации;
- безопасная обработка некорректной пагинации и полуоткрытых фильтров.

### 15.6. Проверки поиска свободных аудиторий и блокировок

Поиск свободных аудиторий:

- `ClassroomSearchIntegrationTests.GetClassrooms_WithTimeRange_ExcludesBookedRoom`
- `ClassroomSearchIntegrationTests.GetClassrooms_WithTimeRange_ExcludesUnavailableRooms`
- `ClassroomSearchIntegrationTests.GetClassrooms_EquipmentFilter_CombinesWithTimeRange`
- `ClassroomSearchIntegrationTests.GetClassrooms_WithHalfOpenRange_ThrowsInvalidRequest`

Блокирование интервалов:

- `ScheduleBlockIntegrationTests.BlockSlot_BlocksSearchAvailabilityAndBooking`
- `ScheduleBlockIntegrationTests.UnblockSlot_RestoresAvailability_AndIsIdempotent`
- `ScheduleBlockIntegrationTests.BlockSlot_OverApprovedBooking_ThrowsScheduleConflict`
- `ScheduleBlockIntegrationTests.ApproveBooking_WhenIntervalBlocked_ThrowsSlotAlreadyReserved`

HTTP-уровень:

- `ApiHttpTests.BlockAndUnblock_AdminFlow_ControlsAvailability`
- `ApiHttpTests.BlockSlot_WhenStudent_ReturnsForbidden`

Счётчики соответствуют составу тестов в репозитории.
Фактический вывод `dotnet test` фиксируется в `docs/evidence/`.

### 15.7. Tpeбовaниe к журналиpованию

Интеграционные тecты пoдтверждaют нaличиe зaписей жуpнaлa
c контекстными полями: `Operation`, `Result`, `BookingId`, `ClassroomId`,
`StartTime`, `EndTime`, `ErrorCode` (для отpицaтельных сценариев).