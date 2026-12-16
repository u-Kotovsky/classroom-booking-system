<#
    Резервная копия PostgreSQL. Дамп пишется внутри контейнера и копируется
    наружу через docker compose cp: перенаправление '>' в PowerShell
    повреждает двоичные данные.
#>
[CmdletBinding()]
param(
    [string]$BackupDirectory = 'backups',
    [string]$DbService = 'db',
    [string]$DbUser = 'booking',
    [string]$DbName = 'classroom_booking'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Invoke-Compose {
    param([string[]]$Arguments, [string]$ErrorMessage)
    & docker compose @Arguments
    if ($LASTEXITCODE -ne 0) { throw $ErrorMessage }
}

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    New-Item -ItemType Directory -Force -Path $BackupDirectory | Out-Null

    $stamp    = Get-Date -Format 'yyyy-MM-dd-HHmmss'
    $fileName = "app-$stamp.dump"
    $hostPath = Join-Path $BackupDirectory $fileName
    $tempPath = "/tmp/$fileName"

    Write-Host 'Проверка доступности PostgreSQL...'
    Invoke-Compose @('exec', '-T', $DbService, 'pg_isready', '-U', $DbUser, '-d', $DbName) `
        'PostgreSQL недоступен. Выполните docker compose up -d.'

    Write-Host "Создание копии $hostPath ..."
    Invoke-Compose @('exec', '-T', $DbService, 'pg_dump', '-U', $DbUser, '-d', $DbName,
        '--format=custom', '--no-owner', '--no-privileges', "--file=$tempPath") `
        'pg_dump завершился с ошибкой.'

    Invoke-Compose @('cp', "${DbService}:$tempPath", $hostPath) `
        'Не удалось скопировать файл копии из контейнера.'

    Invoke-Compose @('exec', '-T', $DbService, 'rm', '-f', $tempPath) `
        'Не удалось удалить временный файл в контейнере.'

    if (-not (Test-Path $hostPath) -or (Get-Item $hostPath).Length -eq 0) {
        throw 'ОШИБКА: файл копии пуст или отсутствует.'
    }

    $size = [math]::Round((Get-Item $hostPath).Length / 1KB, 1)
    Write-Host "Готово: $hostPath ($size КБ)"
    Write-Host "Восстановление: ./deploy/restore.ps1 -BackupFile $hostPath"
}
finally {
    Pop-Location
}