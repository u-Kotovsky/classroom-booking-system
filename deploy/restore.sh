#!/usr/bin/env bash
# Восстановление: приложение остановлено, WAL/SHM удалены, владелец — UID 1654.
set -euo pipefail
BACKUP=${1:?Укажите файл резервной копии, например backups/app-2026-12-11-120000.db}
test -f "$BACKUP"
docker compose stop classroom-booking
docker run --rm \
    -v classroom-booking-db:/data \
    -v "$(pwd)/$(dirname "$BACKUP"):/backup:ro" \
    alpine:3.20 sh -c "rm -f /data/app.db-wal /data/app.db-shm && \
        cp '/backup/$(basename "$BACKUP")' /data/app.db && \
        chown 1654:1654 /data/app.db && chmod 644 /data/app.db"
docker compose start classroom-booking
echo "База восстановлена из $BACKUP"