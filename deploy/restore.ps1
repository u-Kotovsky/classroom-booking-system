#Requires -Version 7.0
[CmdletBinding(DefaultParameterSetName = 'File')]
param(
    [Parameter(ParameterSetName = 'File', Mandatory, Position = 0)][string]$BackupFile,
    [Parameter(ParameterSetName = 'Latest', Mandatory)][switch]$Latest,
    [string]$BackupDirectory = 'backups'
)

$ErrorActionPreference = 'Stop'

if ($Latest) {
    $newest = Get-ChildItem -Path $BackupDirectory -Filter '*.db' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $newest) { throw "В каталоге '$BackupDirectory' нет резервных копий. Выполните ./deploy/backup.ps1." }
    $path = $newest.FullName
}
else {
    if (-not (Test-Path $BackupFile)) {
        $available = (Get-ChildItem -Path $BackupDirectory -Filter '*.db' -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -ExpandProperty Name) -join "`n  "
        throw "Файл '$BackupFile' не найден. Доступные копии:`n  $available`nЛибо выполните ./deploy/restore.ps1 -Latest"
    }
    $path = (Resolve-Path $BackupFile).Path
}

docker compose stop classroom-booking
if ($LASTEXITCODE -ne 0) { throw 'Не удалось остановить приложение.' }

docker compose cp $path classroom-booking:/app/data/app.db
if ($LASTEXITCODE -ne 0) { throw 'Не удалось передать файл в контейнер.' }

docker run --rm --mount 'type=volume,source=classroom-booking-db,target=/data' `
    alpine:3.20 sh -c 'rm -f /data/app.db-wal /data/app.db-shm && chown 1654:1654 /data/app.db && chmod 644 /data/app.db'
if ($LASTEXITCODE -ne 0) { throw 'Не удалось подготовить файл базы.' }

docker compose start classroom-booking
Write-Host "База восстановлена из $path"