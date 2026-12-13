#!/usr/bin/env bash
# Проверка развёртывания из чистой копии репозитория и сбор доказательств.
set -euo pipefail
EVIDENCE=docs/evidence
mkdir -p "$EVIDENCE"
PORT=${APP_PORT:-8080}
BASE="http://127.0.0.1:${PORT}"

count() { docker compose exec -T classroom-booking sqlite3 /app/data/app.db "$1"; }
snapshot() { echo "Users=$(count 'SELECT COUNT(*) FROM Users;') Classrooms=$(count 'SELECT COUNT(*) FROM Classrooms;') Bookings=$(count 'SELECT COUNT(*) FROM Bookings;')"; }
wait_healthy() {
    for _ in $(seq 1 40); do
        if curl -fsS "$BASE/healthz" >/dev/null 2>&1; then return 0; fi
        sleep 5
    done
    echo "Приложение не стало работоспособным" >&2; return 1
}

{ uname -a; docker version; docker compose version; } > "$EVIDENCE/stage6-docker-versions.txt"
docker compose build --progress plain 2>&1 | tee "$EVIDENCE/stage6-docker-build.txt"
docker compose up -d
wait_healthy
docker compose ps > "$EVIDENCE/stage6-docker-compose-ps.txt"
docker compose logs --no-color classroom-booking > "$EVIDENCE/stage6-docker-logs.txt"
curl -fsS "$BASE/healthz" > "$EVIDENCE/stage6-healthz.txt"

{
    echo "== После первого запуска =="; snapshot
    docker compose restart classroom-booking >/dev/null; wait_healthy
    echo "== После restart =="; snapshot
    docker compose up -d --force-recreate classroom-booking >/dev/null; wait_healthy
    echo "== После пересоздания контейнера =="; snapshot
    docker compose build --no-cache classroom-booking >/dev/null
    docker compose up -d classroom-booking >/dev/null; wait_healthy
    echo "== После пересборки образа =="; snapshot
    echo "== Ключи Data Protection =="
    docker compose exec -T classroom-booking sh -c 'ls -l /app/keys | head -5'
    ./deploy/backup.sh
    BACKUP=$(ls -t backups/*.db | head -1)
    echo "== Резервная копия: $BACKUP =="
    docker compose exec -T classroom-booking sqlite3 /app/data/app.db "DELETE FROM Bookings;"
    echo "== После удаления заявок =="; snapshot
    ./deploy/restore.sh "$BACKUP"; wait_healthy
    echo "== После восстановления =="; snapshot
} | tee "$EVIDENCE/stage6-persistence-backup-restore.txt"

echo "Доказательства сохранены в $EVIDENCE. Скриншоты сценариев добавьте вручную."