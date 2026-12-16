@echo off
setlocal
cd /d "%~dp0"

if not exist .env (
    copy .env.example .env >nul
    echo Создан .env из .env.example — при необходимости смените пароли.
)

set "APP_PORT=8080"
for /f "usebackq tokens=1,* delims==" %%a in (".env") do (
    if "%%a"=="APP_PORT" set "APP_PORT=%%b"
)

docker compose up -d --build
if errorlevel 1 (
    echo Ошибка запуска:
    docker compose logs --tail 50
    exit /b 1
)

echo Ожидание готовности приложения...
for /l %%i in (1,1,40) do (
    curl -fsS http://127.0.0.1:%APP_PORT%/healthz >nul 2>&1 && goto :ready
    timeout /t 3 /nobreak >nul
)

echo Приложение не стало готовым за 120 секунд.
docker compose logs --tail 50 classroom-booking db
exit /b 1

:ready
echo.
echo Готово: http://localhost:%APP_PORT%
echo Вход: admin@edu.local / Admin123!
echo Остановка: docker compose down
docker compose ps