#!/usr/bin/env bash
set -euo pipefail
STAMP=$(date +%F-%H%M%S)
mkdir -p backups
docker compose exec -T classroom-booking sqlite3 /app/data/app.db ".backup '/app/data/backup.db'"
docker compose cp classroom-booking:/app/data/backup.db "backups/app-${STAMP}.db"
docker compose exec -T classroom-booking rm -f /app/data/backup.db
docker compose exec -T classroom-booking sqlite3 /app/data/app.db "PRAGMA integrity_check;" >/dev/null
echo "Резервная копия: backups/app-${STAMP}.db"