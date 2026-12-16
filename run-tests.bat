@echo off
setlocal
cd /d "%~dp0"

rem Пароль берём из .env, чтобы не расходился с docker-compose.yml
for /f "usebackq tokens=1,* delims==" %%a in (".env") do (
    if "%%a"=="POSTGRES_PASSWORD" set "PGPASS=%%b"
)
if not defined PGPASS (
    echo В .env не задан POSTGRES_PASSWORD.
    exit /b 1
)

docker compose up -d --wait --wait-timeout 60 db
if errorlevel 1 (
    echo PostgreSQL не стал готовым за 60 секунд.
    docker compose logs db
    exit /b 1
)

set "CLASSROOMBOOKING_TEST_PG=Host=localhost;Port=5432;Username=booking;Password=%PGPASS%"

dotnet build && dotnet test
set "RESULT=%errorlevel%"

docker compose stop db
pause
exit /b %RESULT%