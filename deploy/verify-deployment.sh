#!/usr/bin/env bash
# Проверка развёртывания (PostgreSQL) и сбор доказательств stage6.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

EVIDENCE="docs/evidence"
BASE_URL="http://127.0.0.1:${APP_PORT:-8080}"
ROOM_ID="a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f"
STUDENT_ID="33333333-3333-4333-8333-333333333333"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
mkdir -p "$EVIDENCE" backups

test -f .env || { echo "Создайте .env (ADMIN_PASSWORD, POSTGRES_PASSWORD)." >&2; exit 1; }

db_query() { docker compose exec -T db psql -U booking -d classroom_booking -tAc "$1" | tr -d '[:space:]'; }
counts() {
    printf 'Users=%s Classrooms=%s Bookings=%s Slots=%s\n' \
        "$(db_query 'SELECT COUNT(*) FROM "Users"')" \
        "$(db_query 'SELECT COUNT(*) FROM "Classrooms"')" \
        "$(db_query 'SELECT COUNT(*) FROM "Bookings"')" \
        "$(db_query 'SELECT COUNT(*) FROM "ScheduleSlots"')"
}
wait_health() {
    for _ in $(seq 1 40); do
        curl -fsS "$BASE_URL/healthz" >/dev/null 2>&1 && return 0
        sleep 5
    done
    echo "Приложение не стало доступным." >&2
    docker compose logs --no-color classroom-booking db
    exit 1
}
login() { # email password jar
    local token
    token=$(curl -fsS -c "$3" "$BASE_URL/Account/Login" \
        | grep -o 'name="__RequestVerificationToken"[^>]*value="[^"]*"' \
        | sed 's/.*value="\([^"]*\)".*/\1/')
    curl -sS -b "$3" -c "$3" -o /dev/null -w '%{http_code}' \
        --data-urlencode "Email=$1" --data-urlencode "Password=$2" \
        --data-urlencode "__RequestVerificationToken=$token" \
        "$BASE_URL/Account/Login"
}
status() { curl -sS -b "$2" -o /dev/null -w '%{http_code}' "$BASE_URL$1"; }
json_id() { grep -o '"id":"[^"]*"' | head -1 | cut -d'"' -f4; }

{ uname -a; docker version; docker compose version; } > "$EVIDENCE/stage6-docker-versions.txt"

docker compose config -q
docker compose -f docker-compose.yml -f docker-compose.production.yml config -q

docker compose build > "$EVIDENCE/stage6-docker-build.txt" 2>&1
docker compose up -d
wait_health
curl -fsS "$BASE_URL/healthz" > "$EVIDENCE/stage6-healthz.txt"
docker compose ps > "$EVIDENCE/stage6-docker-compose-ps.txt"
docker compose logs --no-color classroom-booking db > "$EVIDENCE/stage6-docker-logs.txt"

# --- Сценарии ---
SC="$EVIDENCE/stage6-auth-and-scenarios.txt"; : > "$SC"
ADMIN="$TMP/admin.jar"; TEACHER="$TMP/teacher.jar"; STUDENT="$TMP/student.jar"
echo "Вход администратора: $(login admin@edu.local 'Admin123!' "$ADMIN"), /api/bookings → $(status /api/bookings "$ADMIN")" >> "$SC"
login ivanov@edu.local 'Teacher123!' "$TEACHER" >/dev/null
login petrov@edu.local 'Student123!' "$STUDENT" >/dev/null
echo "Преподаватель: /api/bookings → $(status /api/bookings "$TEACHER")" >> "$SC"
echo "Студент: /api/bookings → $(status /api/bookings "$STUDENT")" >> "$SC"

STAMP=$(date +%H%M%S)
NEW_USER=$(curl -fsS -b "$ADMIN" -H 'Content-Type: application/json' \
    -d "{\"fullName\":\"Проверка $STAMP\",\"email\":\"deploy-$STAMP@edu.local\",\"role\":\"Student\",\"password\":\"Pass123!\"}" \
    "$BASE_URL/api/users" | json_id)
echo "Создание пользователя: deploy-$STAMP@edu.local ($NEW_USER)" >> "$SC"
NEW_ROOM=$(curl -fsS -b "$ADMIN" -H 'Content-Type: application/json' \
    -d "{\"name\":\"П-$STAMP\",\"building\":\"Корпус В\",\"capacity\":10,\"type\":\"Лекционная\"}" \
    "$BASE_URL/api/classrooms" | json_id)
echo "Создание аудитории: П-$STAMP ($NEW_ROOM)" >> "$SC"

START=$(date -u -d '+1 day' +%Y-%m-%dT%H:%M:%SZ)
END=$(date -u -d '+1 day +1 hour' +%Y-%m-%dT%H:%M:%SZ)
BOOKING=$(curl -fsS -b "$STUDENT" -H 'Content-Type: application/json' \
    -d "{\"userId\":\"$STUDENT_ID\",\"classroomId\":\"$ROOM_ID\",\"startTime\":\"$START\",\"endTime\":\"$END\",\"purpose\":\"Проверка развёртывания\"}" \
    "$BASE_URL/api/bookings" | json_id)
APPROVED=$(curl -fsS -b "$ADMIN" -X POST "$BASE_URL/api/bookings/$BOOKING/approve")
echo "Заявка создана и подтверждена: $BOOKING → $(echo "$APPROVED" | grep -o '"status":"[^"]*"' | cut -d'"' -f4)" >> "$SC"
CONFLICT=$(curl -sS -b "$STUDENT" -H 'Content-Type: application/json' \
    -w '\n%{http_code}' \
    -d "{\"userId\":\"$STUDENT_ID\",\"classroomId\":\"$ROOM_ID\",\"startTime\":\"$START\",\"endTime\":\"$END\",\"purpose\":\"Конфликт\"}" \
    "$BASE_URL/api/bookings")
echo "Конфликт расписания предотвращён: $(echo "$CONFLICT" | tail -1) $(echo "$CONFLICT" | head -1)" >> "$SC"

# --- Персистентность и резервная копия ---
P="$EVIDENCE/stage6-persistence-backup-restore.txt"
{
    echo "== После создания данных =="; counts
    docker compose restart classroom-booking >/dev/null 2>&1; wait_health
    echo "== После restart =="; counts
    echo "Сессия администратора сохранена: $(status /api/bookings "$ADMIN")"
    docker compose up -d --force-recreate classroom-booking >/dev/null 2>&1; wait_health
    echo "== После пересоздания контейнера =="; counts
    docker compose build classroom-booking >/dev/null 2>&1
    docker compose up -d classroom-booking >/dev/null 2>&1; wait_health
    echo "== После пересборки образа =="; counts
    echo "Сессия после пересборки: $(status /api/bookings "$ADMIN")"
    echo "== Ключи Data Protection =="
    docker compose exec -T classroom-booking ls -l /app/keys
    echo "== Резервная копия =="
    ./deploy/backup.sh
    BACKUP=$(ls -t backups/app-*.dump | head -1)
    echo "== После удаления данных =="
    db_query 'DELETE FROM "ScheduleSlots"; DELETE FROM "Bookings";' >/dev/null
    db_query "DELETE FROM \"Classrooms\" WHERE \"Building\" = 'Корпус В';" >/dev/null
    counts
    echo "== После восстановления =="
    ./deploy/restore.sh "$BACKUP"
    wait_health
    counts
    echo "Заявка после восстановления: $BOOKING → $(db_query "SELECT \"Status\" FROM \"Bookings\" WHERE \"Id\" = '$BOOKING'")"
} > "$P" 2>&1

echo "Готово. Доказательства: $EVIDENCE/stage6-*.txt"