#!/usr/bin/env bash
# Согласованная резервная копия PostgreSQL (pg_dump -Fc) работающей БД.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."

DB_SERVICE="${DB_SERVICE:-db}"
DB_USER="${DB_USER:-booking}"
DB_NAME="${DB_NAME:-classroom_booking}"
BACKUP_DIR="${BACKUP_DIR:-backups}"

STAMP="$(date +%Y-%m-%d-%H%M%S)"
FILE="$BACKUP_DIR/app-$STAMP.dump"

mkdir -p "$BACKUP_DIR"

echo "Проверка доступности PostgreSQL..."
docker compose exec -T "$DB_SERVICE" pg_isready -U "$DB_USER" -d "$DB_NAME" >/dev/null

echo "Создание копии $FILE ..."
docker compose exec -T "$DB_SERVICE" \
    pg_dump -U "$DB_USER" -d "$DB_NAME" \
    --format=custom --no-owner --no-privileges > "$FILE"

test -s "$FILE" || { echo "ОШИБКА: получен пустой файл копии." >&2; rm -f "$FILE"; exit 1; }

echo "Проверка архива..."
docker compose exec -T "$DB_SERVICE" pg_restore --list < "$FILE" >/dev/null

echo "Готово: $FILE ($(du -h "$FILE" | cut -f1))"
echo "Восстановление: ./deploy/restore.sh $FILE"