# Отчёт о развёртывании

| Параметр | Значение |
|---|---|
| Способ развёртывания | Docker Compose: демо (Development) и Production-overlay с nginx/TLS |
| Контейнеры | `classroom-booking-app`, `classroom-booking-db` (postgres:17-alpine), `classroom-booking-proxy` (Production) |
| СУБД | PostgreSQL 17 (Npgsql, EF Core 9.0.4), том `classroom-booking-pg` |
| Резервное копирование | `pg_dump -Fc` → `backups/app-<дата-время>.dump` (ADR-010) |
| Проверка | `./deploy/verify-deployment.sh` (Linux/WSL) / `./deploy/verify-deployment.ps1` (PowerShell 7) |
| Дата проверки | <заполнить после запуска скрипта> |

## Доказательства

| Файл | Содержимое |
|---|---|
| `evidence/stage6-docker-versions.txt` | Версии ОС, Docker Engine, Compose |
| `evidence/stage6-docker-build.txt` | Сборка образа |
| `evidence/stage6-docker-compose-ps.txt` | Состояние контейнеров (app + db, healthy) |
| `evidence/stage6-docker-logs.txt` | Журнал запуска: миграции, отсутствие ошибок |
| `evidence/stage6-healthz.txt` | `ok` от `/healthz` |
| `evidence/stage6-auth-and-scenarios.txt` | Вход ролями, создание пользователя/аудитории, заявка → Approved, конфликт 409 |
| `evidence/stage6-persistence-backup-restore.txt` | Персистентность (restart/recreate/rebuild), сохранность сессии, backup → удаление данных → restore |

## Пользовательские сценарии (скриншоты)

| № | Сценарий | Файл |
|---|---|---|
| 1 | Вход администратора | `evidence/stage6-screenshots/stage6-01-admin-login.png` |
| 2 | Создание пользователя | `evidence/stage6-screenshots/stage6-02-users.png` |
| 3 | Создание аудитории | `evidence/stage6-screenshots/stage6-03-classrooms.png` |
| 4 | Подтверждённая заявка в расписании | `evidence/stage6-screenshots/stage6-04-schedule-approved.png` |
| 5 | Предотвращение конфликта расписания | `evidence/stage6-screenshots/stage6-05-conflict.png` |
| 6 | Заявка подтверждена администратором | `evidence/stage6-screenshots/stage6-06-admin-bookings.png` |
| 7 | Блокировка интервала | `evidence/stage6-screenshots/stage6-07-blocks.png` |
| 8 | Блокировка в расписании | `evidence/stage6-screenshots/stage6-08-schedule-blocked.png` |
| 9 | Авторизация преподавателя | `evidence/stage6-screenshots/stage6-09-teacher-mybookings.png` |
| 10 | Авторизация студента | `evidence/stage6-screenshots/stage6-10-student-mybookings.png` |

Доказательства `stage6-*` пересобраны после перехода на PostgreSQL (ADR-010):
контейнер БД, `pg_dump`/`pg_restore`, отсутствие SQLite-специфичных предупреждений
миграций (`PRAGMA foreign_keys`, rebuild `ScheduleSlots`).