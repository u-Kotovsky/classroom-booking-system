<# Проверка развёртывания (PostgreSQL) и сбор доказательств stage6. #>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    $evidence = 'docs/evidence'
    $appPort = if ($env:APP_PORT) { $env:APP_PORT } else { '8080' }
    $baseUrl = "http://127.0.0.1:$appPort"
    $roomId = 'a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f'
    $studentId = '33333333-3333-4333-8333-333333333333'
    New-Item -ItemType Directory -Force -Path $evidence, 'backups' | Out-Null
    if (-not (Test-Path '.env')) { throw 'Создайте .env (ADMIN_PASSWORD, POSTGRES_PASSWORD).' }

    function Invoke-Psql([string]$Sql) {
        (docker compose exec -T db psql -U booking -d classroom_booking -tAc $Sql).Trim()
    }
    function Get-Counts {
        'Users={0} Classrooms={1} Bookings={2} Slots={3}' -f `
            (Invoke-Psql 'SELECT COUNT(*) FROM "Users"'),
            (Invoke-Psql 'SELECT COUNT(*) FROM "Classrooms"'),
            (Invoke-Psql 'SELECT COUNT(*) FROM "Bookings"'),
            (Invoke-Psql 'SELECT COUNT(*) FROM "ScheduleSlots"')
    }
    function Wait-Health {
        for ($i = 0; $i -lt 40; $i++) {
            try { Invoke-RestMethod "$baseUrl/healthz" | Out-Null; return } catch { Start-Sleep -Seconds 5 }
        }
        docker compose logs --no-color classroom-booking db
        throw 'Приложение не стало доступным.'
    }
    function New-Login([string]$Email, [string]$Password) {
        $page = Invoke-WebRequest "$baseUrl/Account/Login" -SessionVariable session -UseBasicParsing
        $token = [regex]::Match($page.Content, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
        Invoke-WebRequest "$baseUrl/Account/Login" -Method Post -WebSession $session -UseBasicParsing -SkipHttpErrorCheck -Body @{
            Email = $Email; Password = $Password; __RequestVerificationToken = $token
        } | Out-Null
        return $session
    }
    function Get-Status([string]$Path, $Session) {
        [int](Invoke-WebRequest "$baseUrl$Path" -WebSession $Session -UseBasicParsing -SkipHttpErrorCheck).StatusCode
    }

    (uname -a 2>$null), (docker version), (docker compose version) |
        Out-File "$evidence/stage6-docker-versions.txt" -Encoding utf8

    docker compose config -q
    if ($LASTEXITCODE) { throw 'compose config' }
    docker compose -f docker-compose.yml -f docker-compose.production.yml config -q
    if ($LASTEXITCODE) { throw 'compose production config' }

    docker compose build *> "$evidence/stage6-docker-build.txt"
    docker compose up -d
    Wait-Health
    Invoke-RestMethod "$baseUrl/healthz" | Out-File "$evidence/stage6-healthz.txt" -Encoding utf8
    docker compose ps *> "$evidence/stage6-docker-compose-ps.txt"
    docker compose logs --no-color classroom-booking db *> "$evidence/stage6-docker-logs.txt"

    # --- Сценарии ---
    $sc = @()
    $admin = New-Login 'admin@edu.local' 'Admin123!'
    $teacher = New-Login 'ivanov@edu.local' 'Teacher123!'
    $student = New-Login 'petrov@edu.local' 'Student123!'
    $sc += "Вход администратора: cookie выдана, /api/bookings → $(Get-Status '/api/bookings' $admin)"
    $sc += "Преподаватель: /api/bookings → $(Get-Status '/api/bookings' $teacher)"
    $sc += "Студент: /api/bookings → $(Get-Status '/api/bookings' $student)"

    $stamp = Get-Date -Format 'HHmmss'
    $newUser = Invoke-RestMethod "$baseUrl/api/users" -Method Post -WebSession $admin -ContentType 'application/json' -Body (@{
        fullName = "Проверка $stamp"; email = "deploy-$stamp@edu.local"; role = 'Student'; password = 'Pass123!'
    } | ConvertTo-Json)
    $sc += "Создание пользователя: deploy-$stamp@edu.local ($($newUser.id))"
    $newRoom = Invoke-RestMethod "$baseUrl/api/classrooms" -Method Post -WebSession $admin -ContentType 'application/json' -Body (@{
        name = "П-$stamp"; building = 'Корпус В'; capacity = 10; type = 'Лекционная'
    } | ConvertTo-Json)
    $sc += "Создание аудитории: П-$stamp ($($newRoom.id))"

    $start = (Get-Date).ToUniversalTime().AddDays(1)
    $end = $start.AddHours(1)
    $bookingBody = @{
        userId = $studentId; classroomId = $roomId
        startTime = $start.ToString("yyyy-MM-ddTHH:mm:ssZ"); endTime = $end.ToString("yyyy-MM-ddTHH:mm:ssZ")
        purpose = 'Проверка развёртывания'
    } | ConvertTo-Json
    $booking = Invoke-RestMethod "$baseUrl/api/bookings" -Method Post -WebSession $student -ContentType 'application/json' -Body $bookingBody
    $approved = Invoke-RestMethod "$baseUrl/api/bookings/$($booking.id)/approve" -Method Post -WebSession $admin
    $sc += "Заявка создана и подтверждена: $($booking.id) → $($approved.status)"
    $conflict = Invoke-WebRequest "$baseUrl/api/bookings" -Method Post -WebSession $student -ContentType 'application/json' -SkipHttpErrorCheck -Body $bookingBody
    $sc += "Конфликт расписания предотвращён: $([int]$conflict.StatusCode) $($conflict.Content)"
    $sc | Out-File "$evidence/stage6-auth-and-scenarios.txt" -Encoding utf8

    # --- Персистентность и резервная копия ---
    $p = @()
    $p += '== После создания данных =='; $p += Get-Counts
    docker compose restart classroom-booking *> $null; Wait-Health
    $p += '== После restart =='; $p += Get-Counts
    $p += "Сессия администратора сохранена: $(Get-Status '/api/bookings' $admin)"
    docker compose up -d --force-recreate classroom-booking *> $null; Wait-Health
    $p += '== После пересоздания контейнера =='; $p += Get-Counts
    docker compose build classroom-booking *> $null
    docker compose up -d classroom-booking *> $null; Wait-Health
    $p += '== После пересборки образа =='; $p += Get-Counts
    $p += "Сессия после пересборки: $(Get-Status '/api/bookings' $admin)"
    $p += '== Ключи Data Protection =='
    $p += (docker compose exec -T classroom-booking ls -l /app/keys)
    $p += '== Резервная копия =='
    ./deploy/backup.ps1
    $backup = Get-ChildItem backups/app-*.dump | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    $p += '== После удаления данных =='
    Invoke-Psql 'DELETE FROM "ScheduleSlots"; DELETE FROM "Bookings";' | Out-Null
    Invoke-Psql 'DELETE FROM "Classrooms" WHERE "Building" = ''Корпус В'';' | Out-Null
    $p += Get-Counts
    $p += '== После восстановления =='
    ./deploy/restore.ps1 -BackupFile $backup.FullName
    Wait-Health
    $p += Get-Counts
    $status = Invoke-Psql "SELECT ""Status"" FROM ""Bookings"" WHERE ""Id"" = '$($booking.id)'"
    $p += "Заявка после восстановления: $($booking.id) → $status"
    $p | Out-File "$evidence/stage6-persistence-backup-restore.txt" -Encoding utf8

    Write-Host "Готово. Доказательства: $evidence/stage6-*.txt"
}
finally { Pop-Location }