#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$evidence = 'docs/evidence'
New-Item -ItemType Directory -Force -Path $evidence, 'backups' | Out-Null
$port = if ($env:APP_PORT) { $env:APP_PORT } else { '8080' }
$base = "http://127.0.0.1:$port"
$json = 'application/json; charset=utf-8'
$adminId = '11111111-1111-4111-8111-111111111111'

function Save([string]$name, [scriptblock]$block) {
    & $block 2>&1 | Tee-Object -FilePath (Join-Path $evidence $name) | Out-Host
}
function Count([string]$sql) {
    (docker compose exec -T classroom-booking sqlite3 /app/data/app.db $sql).Trim()
}
function Snapshot {
    "Users=$(Count 'SELECT COUNT(*) FROM Users;') " +
    "Classrooms=$(Count 'SELECT COUNT(*) FROM Classrooms;') " +
    "Bookings=$(Count 'SELECT COUNT(*) FROM Bookings;') " +
    "Slots=$(Count 'SELECT COUNT(*) FROM ScheduleSlots;')"
}
function WaitHealthy {
    foreach ($i in 1..40) {
        try { Invoke-RestMethod "$base/healthz" -TimeoutSec 5 | Out-Null; return }
        catch { Start-Sleep -Seconds 5 }
    }
    throw 'Приложение не стало работоспособным.'
}
function New-Session([string]$email, [string]$password, [int]$expectedApiStatus) {
    $page = Invoke-WebRequest "$base/Account/Login" -SessionVariable session -UseBasicParsing
    $token = [regex]::Match($page.Content, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
    if (-not $token) { throw 'На странице входа не найден antiforgery-токен.' }

    # Редирект после входа разрешаем: PowerShell не отдаёт 302 при -MaximumRedirection 0.
    Invoke-WebRequest "$base/Account/Login" -Method Post -WebSession $session -UseBasicParsing -Body @{
        Email = $email; Password = $password; __RequestVerificationToken = $token
    } | Out-Null

    # /api/* не редиректит: 200 — Admin, 403 — аутентифицирован без роли, 401 — входа нет.
    $probe = Invoke-WebRequest "$base/api/bookings" -WebSession $session -UseBasicParsing -SkipHttpErrorCheck
    if ([int]$probe.StatusCode -ne $expectedApiStatus) {
        throw "Вход '$email' не подтверждён: /api/bookings → $([int]$probe.StatusCode), ожидался $expectedApiStatus."
    }
    return $session
}
function Get-Body($response) {
    if ($response.Content -is [byte[]]) {
        return [System.Text.Encoding]::UTF8.GetString($response.Content)
    }
    return [string]$response.Content
}

Save 'stage6-docker-versions.txt' {
    "OS: $([System.Environment]::OSVersion.VersionString)"
    docker version
    docker compose version
}
Save 'stage6-docker-build.txt' { docker compose --progress plain build }

docker compose up -d --remove-orphans
WaitHealthy
Save 'stage6-docker-compose-ps.txt' { docker compose ps }
Save 'stage6-docker-logs.txt' { docker compose logs --no-color classroom-booking }
Save 'stage6-healthz.txt' { Invoke-RestMethod "$base/healthz" }

$scenarios = @()
$admin = New-Session 'admin@edu.local' 'Admin123!' 200
$scenarios += 'Вход администратора: cookie выдана, /api/bookings → 200'

$teacher = New-Session 'ivanov@edu.local' 'Teacher123!' 403
$student = New-Session 'petrov@edu.local' 'Student123!' 403
$teacherPage = Invoke-WebRequest "$base/MyBookings" -WebSession $teacher -UseBasicParsing -SkipHttpErrorCheck
$studentPage = Invoke-WebRequest "$base/MyBookings" -WebSession $student -UseBasicParsing -SkipHttpErrorCheck
if ([int]$teacherPage.StatusCode -ne 200 -or [int]$studentPage.StatusCode -ne 200) {
    throw 'Раздел «Мои заявки» недоступен преподавателю или студенту.'
}
$scenarios += 'Вход преподавателя и студента: «Мои заявки» → 200, /api/bookings → 403'

$newUser = Invoke-RestMethod "$base/api/users" -Method Post -WebSession $admin -ContentType $json -Body (@{
    fullName = 'Проверка Развёртывания'
    email    = "deploy-$((Get-Date).ToString('HHmmss'))@edu.local"
    role     = 'Student'
    password = 'Deploy123!'
} | ConvertTo-Json)
$scenarios += "Создание пользователя: $($newUser.email) ($($newUser.id))"

$room = Invoke-RestMethod "$base/api/classrooms" -Method Post -WebSession $admin -ContentType $json -Body (@{
    name      = "П-$((Get-Date).ToString('HHmmss'))"
    building  = 'Корпус А'
    capacity  = 12
    type      = 'Семинарная'
    equipment = 'HDMI'
} | ConvertTo-Json)
$scenarios += "Создание аудитории: $($room.name) ($($room.id))"

$start = (Get-Date).ToUniversalTime().AddHours(2)
$booking = Invoke-RestMethod "$base/api/bookings" -Method Post -WebSession $admin -ContentType $json -Body (@{
    userId      = $adminId
    classroomId = $room.id
    startTime   = $start.ToString('yyyy-MM-ddTHH:mm:ssZ')
    endTime     = $start.AddHours(1).ToString('yyyy-MM-ddTHH:mm:ssZ')
    purpose     = 'Проверка развёртывания'
} | ConvertTo-Json)
$approved = Invoke-RestMethod "$base/api/bookings/$($booking.id)/approve" -Method Post -WebSession $admin
if ($approved.status -ne 'Approved') { throw "Заявка не подтверждена: $($approved.status)" }
$scenarios += "Заявка создана и подтверждена: $($booking.id) → $($approved.status)"

$conflict = Invoke-WebRequest "$base/api/bookings" -Method Post -WebSession $admin -ContentType $json `
    -SkipHttpErrorCheck -Body (@{
        userId      = $adminId
        classroomId = $room.id
        startTime   = $start.AddMinutes(30).ToString('yyyy-MM-ddTHH:mm:ssZ')
        endTime     = $start.AddMinutes(90).ToString('yyyy-MM-ddTHH:mm:ssZ')
        purpose     = 'Пересечение'
    } | ConvertTo-Json)
if ([int]$conflict.StatusCode -ne 409) {
    throw "Конфликт расписания не предотвращён: $([int]$conflict.StatusCode)"
}
$scenarios += "Конфликт расписания предотвращён: 409 $(Get-Body $conflict)"

$log = @()
$log += '== Сценарии =='; $log += $scenarios
$log += '== После создания данных =='; $log += Snapshot

docker compose restart classroom-booking | Out-Null; WaitHealthy
$afterRestart = Invoke-WebRequest "$base/api/bookings" -WebSession $admin -UseBasicParsing -SkipHttpErrorCheck
if ([int]$afterRestart.StatusCode -ne 200) {
    throw 'Сессия не сохранилась после restart (ключи Data Protection).'
}
$log += '== После restart =='; $log += Snapshot; $log += 'Сессия администратора сохранена: 200'

docker compose up -d --force-recreate --remove-orphans classroom-booking | Out-Null; WaitHealthy
$log += '== После пересоздания контейнера =='; $log += Snapshot

docker compose --progress plain build --no-cache classroom-booking | Out-Null
docker compose up -d --remove-orphans classroom-booking | Out-Null; WaitHealthy
$afterRebuild = Invoke-WebRequest "$base/api/bookings" -WebSession $admin -UseBasicParsing -SkipHttpErrorCheck
$log += '== После пересборки образа =='; $log += Snapshot
$log += "Сессия после пересборки: $([int]$afterRebuild.StatusCode)"
$log += '== Ключи Data Protection =='
$log += (docker compose exec -T classroom-booking sh -c 'ls -l /app/keys')

./deploy/backup.ps1
$backup = Get-ChildItem backups\*.db | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$log += "== Резервная копия: $($backup.Name) =="

$roomGuid = "$($room.id)".ToUpperInvariant()
docker compose exec -T classroom-booking sqlite3 /app/data/app.db `
    "DELETE FROM ScheduleSlots; DELETE FROM Bookings; DELETE FROM Classrooms WHERE Id = '$roomGuid';"
$log += '== После удаления данных =='; $log += Snapshot

./deploy/restore.ps1 -Latest
WaitHealthy
$log += '== После восстановления =='; $log += Snapshot
$restored = Invoke-RestMethod "$base/api/bookings/$($booking.id)" -WebSession $admin
if ($restored.status -ne 'Approved') { throw 'После восстановления заявка не найдена или статус изменился.' }
$log += "Заявка после восстановления: $($restored.id) → $($restored.status)"

$log | Tee-Object -FilePath (Join-Path $evidence 'stage6-persistence-backup-restore.txt')
$scenarios | Set-Content (Join-Path $evidence 'stage6-auth-and-scenarios.txt') -Encoding utf8
Write-Host "Доказательства сохранены в $evidence. Скриншоты сценариев добавьте вручную."