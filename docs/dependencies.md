# Перечень зависимостей

## Внутренние зависимости

```mermaid
graph TD
    Api[ClassroomBooking.Api]
    Bookings[ClassroomBooking.Bookings]
    Classrooms[ClassroomBooking.Classrooms]
    Schedule[ClassroomBooking.Schedule]
    Users[ClassroomBooking.Users]
    Contracts[ClassroomBooking.Contracts]

    Api --> Bookings
    Api --> Classrooms
    Api --> Schedule
    Api --> Users
    Api --> Contracts

    Bookings --> Contracts
    Classrooms --> Contracts
    Schedule --> Contracts
    Users --> Contracts
```

Бизнес-модули не обращаются напрямую к внутренним классам друг друга.  
Взаимодействие выполняется через публичные контракты.

Например:

```text
BookingModule → IScheduleConflictService → ScheduleModule
```

Это позволяет уменьшить связанность модулей.

## Внешние зависимости

| Зависимость | Версия | Назначение |
|-------------|--------|------------|
| .NET | net9.0 | Целевая платформа |
| ASP.NET Core | net9.0 | Серверный HTTP API |
| Microsoft.AspNetCore.OpenApi | 9.0.4 | Публикация документа OpenAPI |
| Microsoft.Extensions.Logging.Abstractions | 9.0.4 | Журналирование в модулях |
| Microsoft.Extensions.Logging | 9.0.4 | Журналирование в интеграционных тестах |
| Microsoft.AspNetCore.Mvc.Testing | 9.0.4 | Проверки HTTP-уровня |
| xUnit | 2.9.2 | Модульное и интеграционное тестирование |
| Git | — | Контроль версий |
| Entity Framework Core, SQLite | не подключены | Постоянное хранение — следующий этап (ADR-003) |
| Microsoft.Extensions.Identity.Core | 9.0.4 | Хэширование паролей (PasswordHasher) |
| Cookie Authentication | в составе ASP.NET Core | Аутентификация веб-интерфейса и API |

Конкретные версии библиотек фиксируются в файлах проектов `.csproj`.