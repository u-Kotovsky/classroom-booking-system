# ADR-010: Переход на PostgreSQL

## Статус

Принято. Заменяет ADR-006 (EF Core + SQLite).

## Контекст

На этапах 6–7 система использовала SQLite (ADR-006). Выявлены ограничения:

1. **Конкурентность.** SQLite сериализует запись; при высокой нагрузке — `SQLITE_BUSY`.
   Повторы с экспоненциальной задержкой усложняли код и не гарантировали успех.
2. **Ссылочная целостность между модулями.** Каждый модуль использует отдельный
   `DbContext`. Внешние ключи между таблицами разных контекстов в EF Core недоступны,
   а добавление FK в SQLite требует пересоздания таблиц и удаления триггеров.
   Пришлось реализовать 14 триггеров `BEFORE INSERT/UPDATE/DELETE` на чистом SQL.
3. **Запрет пересечений интервалов.** В SQLite нет встроенных средств для
   ограничения пересечения диапазонов — только триггеры `AFTER INSERT/UPDATE`
   с ручным `SELECT ... WHERE ... OVERLAPS`.
4. **Регистронезависимый поиск.** `COLLATE NOCASE` и `upper()` в SQLite работают
   только для ASCII. Кириллические e-mail и названия аудиторий требуют
   нормализации на стороне приложения.
5. **Точность времени.** SQLite хранит `DateTime` как текст; нет нативного типа
   `timestamp with time zone`. Сравнения зависят от формата строки.
6. **Production-готовность.** SQLite — один файл, один писатель. Нет встроенной
   репликации, резервного копирования на горячую, пула соединений.

## Решение

Перевести хранение на **PostgreSQL 17** с провайдером `Npgsql.EntityFrameworkCore.PostgreSQL 9.0.4`.

### Ключевые изменения

| Область | SQLite | PostgreSQL |
|---|---|---|
| Провайдер EF Core | `Microsoft.EntityFrameworkCore.Sqlite` | `Npgsql.EntityFrameworkCore.PostgreSQL` |
| Идентификаторы | `TEXT` (GUID как строка) | `uuid` |
| Время | `TEXT` (ISO 8601) | `timestamp with time zone` |
| Регистронезависимый текст | `COLLATE NOCASE` (только ASCII) | `citext` |
| Запрет пересечений | Триггеры `AFTER INSERT/UPDATE` | `EXCLUDE USING gist` с `tstzrange` |
| Ссылочная целостность | 14 ручных триггеров | `FOREIGN KEY ... ON DELETE RESTRICT` + plpgsql-триггер для cross-schema |
| Конкурентность | `PRAGMA busy_timeout` + повторы | `SERIALIZABLE` + `SELECT ... FOR UPDATE` |
| История миграций | `__EFMigrationsHistory` (одна) | `__EFMigrationsHistory_<Модуль>` (раздельные) |
| Резервное копирование | `.backup` (файловая копия) | `pg_dump -Fc` (онлайн) |

### Схема данных

- Типы колонок: `uuid`, `citext`, `character varying(N)`, `timestamp with time zone`, `integer`.
- Ограничение пересечений слотов:
  ```sql
  ALTER TABLE "ScheduleSlots" ADD CONSTRAINT "EX_ScheduleSlots_NoOverlap"
  EXCLUDE USING gist (
      "ClassroomId" WITH =,
      tstzrange("StartTime", "EndTime") WITH &&
  ) WHERE ("Status" <> 'Free');
```

## Последствия

**Положительные:**
- Конкурентный доступ без `STORAGE_BUSY`
- Нативная ссылочная целостность между модулями
- Встроенный запрет пересечений интервалов
- Регистронезависимый поиск через `citext`
- Онлайн-резервное копирование `pg_dump`

**Отрицательные:**
- Требуется отдельный контейнер БД
- Миграции с SQLite не поддерживаются (только ручной перенос данных)
- Сложнее локальная разработка без Docker

**Миграция данных:**
1. Экспорт из SQLite: `.dump` или CSV
2. Очистка и нормализация (ключи, регистр)
3. Импорт в PostgreSQL через `psql` или ETL-скрипт