#Requires -Version 5.1
<#
.SYNOPSIS
    Configures and starts the full Windows development environment.
.DESCRIPTION
    Installs client dependencies, starts the three local databases, configures
    and launches the APIs and Vite, then checks that each endpoint is ready.
#>

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$clientRoot = Join-Path $repoRoot 'apps\game-client'
. "$PSScriptRoot\ensure-player-auth-secrets.ps1"

function Start-LedsService {
    param([string]$RelativeDirectory, [string]$Command)

    $directory = (Join-Path $repoRoot $RelativeDirectory).Replace("'", "''")
    # Keep the repository path in the command line so stop-dev.ps1 can identify this window.
    Start-Process -FilePath 'powershell.exe' -ArgumentList "-NoProfile -NoExit -Command Set-Location -LiteralPath '$directory'; $Command"
}

function Wait-LedsService {
    param([string]$Name, [uri]$Url)

    $deadline = [DateTime]::UtcNow.AddMinutes(4)
    do {
        try {
            $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 2
            if ($response.StatusCode -eq 200) {
                Write-Host "  $Name is ready: $Url" -ForegroundColor Green
                return
            }
        }
        catch {
            Write-Verbose ("{0} is not ready yet: {1}" -f $Name, $_.Exception.Message)
        }
        Start-Sleep -Seconds 2
    } while ([DateTime]::UtcNow -lt $deadline)

    throw "$Name did not start at $Url. Check its PowerShell window for the error before restarting."
}

foreach ($command in @('dotnet', 'docker', 'node', 'npm.cmd')) {
    if (-not (Get-Command $command -ErrorAction SilentlyContinue)) {
        throw "$command was not found. Install the .NET SDK, Node.js and Docker Desktop before running this script."
    }
}

$occupiedPorts = [System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() |
    Where-Object { $_.Port -in @(5173, 5187, 5189, 5193) } |
    Select-Object -ExpandProperty Port -Unique
if ($occupiedPorts) {
    throw "Required local ports already in use: $($occupiedPorts -join ', '). Stop the previous client and APIs first."
}

Write-Host '=== Le tome des silences - Infinite way | Local development ===' -ForegroundColor Cyan
Push-Location $repoRoot
try {
    & dotnet --version
    if ($LASTEXITCODE -ne 0) {
        throw 'Install the .NET SDK version specified in global.json.'
    }

    & docker info | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw 'Docker is not running. Start Docker Desktop and try again.'
    }

    Write-Host 'Installing client dependencies from package-lock.json...' -ForegroundColor Yellow
    & npm.cmd --prefix $clientRoot ci
    if ($LASTEXITCODE -ne 0) {
        throw 'npm ci failed. Correct the error above before restarting.'
    }

    Write-Host 'Starting and checking the local PostgreSQL containers...' -ForegroundColor Yellow
    & docker compose -f (Join-Path $repoRoot 'docker-compose.dev.yml') up -d --wait --wait-timeout 90
    if ($LASTEXITCODE -ne 0) {
        throw 'The local PostgreSQL containers did not become ready. Check the Docker output above.'
    }

    # Always use the local Docker stack, even if a different connection was configured in this shell.
    # These settings are inherited by the child processes only and restored in this shell.
    $settings = @{
        DOTNET_ENVIRONMENT = 'Development'
        ConnectionStrings__GameEngineDb = 'Host=127.0.0.1;Port=5432;Database=leds_game_engine;Username=postgres;Password=postgres'
        ConnectionStrings__PlayerDb = 'Host=127.0.0.1;Port=5433;Database=leds_player;Username=postgres;Password=postgres'
        ConnectionStrings__CatalogDb = 'Host=127.0.0.1;Port=5434;Database=leds_catalog;Username=postgres;Password=postgres'
        CatalogContent__RunsEnabled = 'true'
        CatalogContent__PublishHallCombatLoop = 'true'
        CatalogSeed__ApplyOnStartup = 'false'
        CatalogGateway__BaseUrl = 'http://localhost:5193'
        PlayerGateway__BaseUrl = 'http://localhost:5189'
        Cors__AllowedOrigins__0 = 'http://localhost:5173'
        DevTools__Enabled = 'true'
        VITE_GAME_CLIENT_DEVTOOLS_ENABLED = 'true'
        VITE_GAME_ENGINE_API_URL = 'http://localhost:5187'
        VITE_PLAYER_API_URL = 'http://localhost:5189'
    }
    $previous = @{}
    $secretSettings = @('Authentication__Jwt__SigningKey', 'Authentication__MfaProtectionKey',
        'Authentication__InternalServiceKey', 'PlayerGateway__InternalServiceKey', 'DevTools__Token')
    foreach ($name in (@($settings.Keys) + $secretSettings)) {
        $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
    }

    try {
        foreach ($name in $settings.Keys) {
            [Environment]::SetEnvironmentVariable($name, $settings[$name], 'Process')
        }

        Initialize-LedsPlayerAuthenticationSecrets -RepositoryRoot $repoRoot
        $env:Authentication__InternalServiceKey = $env:PlayerGateway__InternalServiceKey
        $localDevToolsToken = Get-LedsLocalDevToolsToken -RepositoryRoot $repoRoot
        $env:DevTools__Token = $localDevToolsToken

        Write-Host 'Launching the APIs...' -ForegroundColor Yellow
        Start-LedsService 'services\catalog' 'dotnet run --project src\Leds.Catalog.Api --launch-profile http'
        Start-LedsService 'services\player' 'dotnet run --project src\Leds.Player.Api --launch-profile http'
        Start-LedsService 'services\game-engine' 'dotnet run --project src\Leds.GameEngine.Api --launch-profile http'
        Wait-LedsService 'Catalog API' 'http://localhost:5193/health/live'
        Wait-LedsService 'Player API' 'http://localhost:5189/health/live'
        Wait-LedsService 'Game Engine API' 'http://localhost:5187/health/live'

        Write-Host 'Launching the web client...' -ForegroundColor Yellow
        Start-LedsService 'apps\game-client' 'npm.cmd run dev -- --host localhost --port 5173 --strictPort'
        Wait-LedsService 'Web client' 'http://localhost:5173/'
    }
    finally {
        foreach ($name in $previous.Keys) {
            [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process')
        }
    }
}
finally {
    Pop-Location
}

Write-Host ''
Write-Host '=== Ready: http://localhost:5173 ===' -ForegroundColor Cyan
Write-Host "Local DevTools token (paste only in the developer island panel): $localDevToolsToken" -ForegroundColor DarkCyan
Write-Host 'To stop: .\scripts\dev\stop-dev.ps1' -ForegroundColor Yellow
