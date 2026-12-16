<#
    Восстановление БД из копии pg_dump -Fc. Приложение останавливается,
    объекты БД пересоздаются (pg_restore --clean --if-exists).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BackupFile,
    [string]$DbService = 'db',
    [string]$AppService = 'classroom-booking',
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
    $resolved = Resolve-Path -LiteralPath $BackupFile -ErrorAction Stop
    $tempPath = '/tmp/restore.dump'

    Write-Host 'Запуск БД...'
    Invoke-Compose @('up', '-d', $DbService) 'Не удалось запустить контейнер БД.'

    $ready = $false
    for ($i = 0; $i -lt 30; $i++) {
        & docker compose exec -T $DbService pg_isready -U $DbUser -d $DbName *> $null
        if ($LASTEXITCODE -eq 0) { $ready = $true; break }
        Start-Sleep -Seconds 2
    }
    if (-not $ready) { throw 'PostgreSQL не стал доступен за 60 секунд.' }

    Write-Host 'Передача архива в контейнер...'
    Invoke-Compose @('cp', $resolved.Path, "${DbService}:$tempPath") `
        'Не удалось скопировать файл копии в контейнер.'

    Write-Host 'Проверка архива...'
    Invoke-Compose @('exec', '-T', $DbService, 'pg_restore', '--list', $tempPath) `
        'Файл не является корректным архивом pg_dump.'

    Write-Host 'Остановка приложения...'
    Invoke-Compose @('stop', $AppService) 'Не удалось остановить приложение.'

    Write-Host 'Восстановление...'
    try {
        Invoke-Compose @('exec', '-T', $DbService, 'pg_restore', '-U', $DbUser, '-d', $DbName,
            '--clean', '--if-exists', '--no-owner', '--no-privileges', '--exit-on-error', $tempPath) `
            'pg_restore завершился с ошибкой.'
    }
    finally {
        & docker compose exec -T $DbService rm -f $tempPath *> $null
        Write-Host 'Запуск приложения...'
        & docker compose start $AppService
    }

    Write-Host 'Готово. Проверка: Invoke-RestMethod http://127.0.0.1:8080/healthz'
}
finally {
    Pop-Location
}