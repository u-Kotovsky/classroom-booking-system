#Requires -Version 7.0
[CmdletBinding()]
param([string]$OutputDirectory = 'backups')

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$target = Join-Path $OutputDirectory ("app-{0}.db" -f (Get-Date -Format 'yyyy-MM-dd-HHmmss'))

# Согласованная копия штатным Online Backup API SQLite; остановка не требуется.
docker compose exec -T classroom-booking sqlite3 /app/data/app.db ".backup '/app/data/backup.db'"
if ($LASTEXITCODE -ne 0) { throw 'Не удалось создать резервную копию.' }

$check = docker compose exec -T classroom-booking sqlite3 /app/data/backup.db 'PRAGMA integrity_check;'
if ($check.Trim() -ne 'ok') { throw "Резервная копия повреждена: $check" }

docker compose cp classroom-booking:/app/data/backup.db $target
if ($LASTEXITCODE -ne 0) { throw 'Не удалось скопировать файл из контейнера.' }
docker compose exec -T classroom-booking rm -f /app/data/backup.db

Write-Host "Резервная копия: $target (integrity_check = ok)"