#!/usr/bin/env bash
# Восстановление БД из копии pg_dump -Fc с остановкой приложения.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."

FILE="${1:?Использование: ./deploy/restore.sh backups/app-<дата-время>.dump}"
test -f "$FILE" || { echo "ОШИБКА: файл не найден: $FILE" >&2; exit 1; }

DB_SERVICE="${DB_SERVICE:-db}"
APP_SERVICE="${APP_SERVICE:-classroom-booking}"
DB_USER="${DB_USER:-booking}"
DB_NAME="${DB_NAME:-classroom_booking}"

echo "Проверка архива..."
docker compose exec -T "$DB_SERVICE" pg_restore --list < "$FILE" >/dev/null

echo "Остановка приложения..."
docker compose stop "$APP_SERVICE"

echo "Запуск БД..."
docker compose up -d "$DB_SERVICE"
for i in $(seq 1 30); do
    if docker compose exec -T "$DB_SERVICE" pg_isready -U "$DB_USER" -d "$DB_NAME" >/dev/null 2>&1; then
        break
    fi
    sleep 2
done
docker compose exec -T "$DB_SERVICE" pg_isready -U "$DB_USER" -d "$DB_NAME" >/dev/null

echo "Восстановление из $FILE ..."
docker compose exec -T "$DB_SERVICE" \
    pg_restore -U "$DB_USER" -d "$DB_NAME" \
    --clean --if-exists --no-owner --no-privileges --exit-on-error < "$FILE"

echo "Запуск приложения..."
docker compose start "$APP_SERVICE"

echo "Готово. Проверка: curl http://127.0.0.1:\${APP_PORT:-8080}/healthz"