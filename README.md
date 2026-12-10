# Бронирование учебных аудиторий

Учебный курсовой проект по разработке информационной системы для бронирования учебных аудиторий.

Проект выполнен с использованием стека C# / .NET 9 и системы контроля версий Git.

## Технологии

- .NET 9 SDK
- C#
- ASP.NET Core
- Entity Framework Core
- SQLite
- xUnit
- Git
- Markdown
- dotnet CLI

## Требования

Для работы с проектом необходимо установить следующее программное обеспечение:

- [.NET SDK 9.0.200+](https://dotnet.microsoft.com/download/dotnet)
- [VS 2022 17.13+](https://visualstudio.microsoft.com/downloads/)
- Git

## Клонирование репозитория

После установки всех требований необходимо клонировать локальную копию репозитория:

```bash
git clone https://github.com/u-Kotovsky/classroom-booking-system.git
```

## Сборка

Для восстановления зависимостей и сборки проекта выполните команды:

```bash
dotnet restore
dotnet build
```

Успешная сборка означает, что все проекты решения корректно скомпилированы и зависимости восстановлены.

## Тесты

Для запуска тестов выполните:

```bash
dotnet restore
dotnet test
```

Тесты позволяют проверить корректность работы модулей проекта и основные сценарии использования системы.

## Запуск

Для запуска приложения выполните команду:

```bash
dotnet restore
dotnet run --project src/ClassroomBooking.Api
```

## Веб-интерфейс и вход

После запуска доступен веб-интерфейс: `http://localhost:5286/`.

| Раздел | Адрес | Доступ |
|---|---|---|
| Каталог аудиторий | `/` | все |
| Расписание и заявка | `/Classroom/{id}` | просмотр — все, заявка — вход |
| Мои заявки | `/MyBookings` | вход |
| Заявки (подтверждение/отклонение/отмена) | `/Admin/Bookings` | Admin |
| Управление аудиториями | `/Admin/Classrooms` | Admin |
| Пользователи | `/Admin/Users` | Admin |
| Вход / выход | `/Account/Login`, `/Account/Logout` | все |
| Смена пароля | `/Account/ChangePassword` | вход |

Учебные учетные записи (пароли создаются только при запуске в Development):

| Роль | E-mail | Пароль |
|---|---|---|
| Администратор | admin@edu.local | Admin123! |
| Преподаватель | ivanov@edu.local | Teacher123! |
| Студент | petrov@edu.local | Student123! |

Время в формах указывается в UTC (`docs/contracts.md` §1, п. 6).
Для промышленной эксплуатации пароли необходимо сменить и включить HTTPS.

## Структура репозитория

```text
classroom-booking-system/
 ├── src/
 │   ├── ClassroomBooking.Api/
 │   ├── ClassroomBooking.Classrooms/
 │   ├── ClassroomBooking.Bookings/
 │   ├── ClassroomBooking.Schedule/
 │   ├── ClassroomBooking.Users/
 │   └── ClassroomBooking.Contracts/
 ├── tests/
 │   ├── ClassroomBooking.UnitTests/
 │   └── ClassroomBooking.IntegrationTests/
 ├── docs/
 │   ├── project-scope.md
 │   ├── modules.md
 │   ├── architecture.md
 │   ├── database.md
 │   ├── dependencies.md
 │   ├── contracts.md
 │   ├── testing.md
 │   ├── logging.md
 │   ├── version-control.md
 │   ├── evidence/
 │   └── decisions/
 │       ├── ADR-001-modular-architecture.md
 │       ├── ADR-002-module-contracts.md
 │       ├── ADR-003-in-memory-storage.md
 │       ├── ADR-004-compensating-operations.md
 │       ├── ADR-005-cookie-authentication.md
 │       ├── ADR-006-efcore-sqlite.md
 │       ├── ADR-007-equipment-and-slot-blocking.md
 │       └── ADR-008-domain-limits-and-integrity.md
 ├── .gitignore
 ├── .editorconfig
 ├── .gitattributes
 ├── README.md
 └── ClassroomBooking.slnx
```

## API

Документ OpenAPI (только в Development): `http://localhost:5286/openapi/v1.json`.
Полный перечень точек входа и кодов ошибок — `docs/contracts.md` §5, §12–13.

Начальные данные (создаются при запуске):

| Объект | Идентификатор |
|---|---|
| Аудитория А-101 | `a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f` |
| Аудитория А-205 | `a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c40` |
| Аудитория Б-102 (на обслуживании) | `a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42` |
| Аудитория Б-310 | `a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c41` |
| Администратор | `11111111-1111-4111-8111-111111111111` |
| Преподаватель | `22222222-2222-4222-8222-222222222222` |
| Студент | `33333333-3333-4333-8333-333333333333` |

Пример поиска свободной аудитории на интервал:

```powershell
Invoke-RestMethod 'http://localhost:5286/api/classrooms?from=2026-12-11T09:00:00Z&to=2026-12-11T10:30:00Z&equipment=HDMI'
```

`POST /api/bookings` требует входа: выполните вход через `/Account/Login`
и передавайте cookie сессии (`-WebSession`).

Хранение данных — SQLite через EF Core (`app.db` в каталоге запуска).
Миграции применяются при старте. Учебные пароли создаются только в Development;
в Production пароль администратора задаётся переменной окружения `Bootstrap__AdminPassword`.