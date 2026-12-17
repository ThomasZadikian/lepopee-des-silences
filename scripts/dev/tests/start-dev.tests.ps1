#Requires -Version 5.1
# Run with: powershell -NoProfile -File .\scripts\dev\tests\start-dev.tests.ps1
# No Docker, installed Node.js or .NET SDK, or listening services required.
$ErrorActionPreference = 'Stop'
$startScript = Join-Path (Split-Path -Parent $PSScriptRoot) 'start-dev.ps1'
$global:LedsLauncherTest = @{
    NativeCommands = [System.Collections.Generic.List[string]]::new()
    Started = [System.Collections.Generic.List[hashtable]]::new()
    Probed = [System.Collections.Generic.List[string]]::new()
    Secrets = @{}
    NpmExitCode = 0
}

function Assert-LedsStartup {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

function dotnet {
    $global:LASTEXITCODE = 0
    switch ($args[1]) {
        'list' {
            foreach ($name in $global:LedsLauncherTest.Secrets.Keys) { "$name = $($global:LedsLauncherTest.Secrets[$name])" }
        }
        'set' { $global:LedsLauncherTest.Secrets[$args[2]] = $args[3] }
    }
}

function docker {
    $global:LASTEXITCODE = 0
    $global:LedsLauncherTest.NativeCommands.Add("docker $($args -join ' ')")
}

function node { $global:LASTEXITCODE = 0 }

function npm.cmd {
    $global:LASTEXITCODE = $global:LedsLauncherTest.NpmExitCode
    $global:LedsLauncherTest.NativeCommands.Add("npm.cmd $($args -join ' ')")
}

function Invoke-TestServiceProcess {
    param([string]$FilePath, [string]$ArgumentList)
    $global:LedsLauncherTest.Started.Add(@{
        FilePath = $FilePath
        Command = $ArgumentList
        Environment = $env:DOTNET_ENVIRONMENT
        EngineDb = $env:ConnectionStrings__GameEngineDb
        PlayerDb = $env:ConnectionStrings__PlayerDb
        CatalogDb = $env:ConnectionStrings__CatalogDb
        Seed = $env:CatalogSeed__ApplyOnStartup
        RunsEnabled = $env:CatalogContent__RunsEnabled
        PublishHall = $env:CatalogContent__PublishHallCombatLoop
        Cors = $env:Cors__AllowedOrigins__0
        DevTools = $env:DevTools__Enabled
        DevToolsToken = $env:DevTools__Token
        ViteDevTools = $env:VITE_GAME_CLIENT_DEVTOOLS_ENABLED
        ViteEngine = $env:VITE_GAME_ENGINE_API_URL
        VitePlayer = $env:VITE_PLAYER_API_URL
        CatalogGateway = $env:CatalogGateway__BaseUrl
        PlayerGateway = $env:PlayerGateway__BaseUrl
        InternalKeyPairMatches = ($env:PlayerGateway__InternalServiceKey -eq $env:Authentication__InternalServiceKey)
    })
}

function Invoke-TestReadinessRequest {
    param([uri]$Uri, [switch]$UseBasicParsing, [int]$TimeoutSec)
    $global:LedsLauncherTest.Probed.Add($Uri.AbsoluteUri)
    [pscustomobject]@{ StatusCode = 200 }
}

# Redirect just these calls within this standalone test script and its children.
Set-Alias -Name Start-Process -Value Invoke-TestServiceProcess -Scope Script
Set-Alias -Name Invoke-WebRequest -Value Invoke-TestReadinessRequest -Scope Script

$previousDb = $env:ConnectionStrings__CatalogDb
$previousDotnetEnvironment = $env:DOTNET_ENVIRONMENT
$previousDevToolsToken = $env:DevTools__Token
$previousDevToolsOverride = $env:GAME_ENGINE_DEVTOOLS_TOKEN
try {
    $env:ConnectionStrings__CatalogDb = 'Host=remote.invalid'
    $env:DOTNET_ENVIRONMENT = 'Production'
    Remove-Item Env:GAME_ENGINE_DEVTOOLS_TOKEN, Env:DevTools__Token -ErrorAction SilentlyContinue

    & $startScript
    Assert-LedsStartup ($global:LedsLauncherTest.NativeCommands.Count -eq 3) 'Expected Docker check, npm ci and compose up.'
    Assert-LedsStartup ($global:LedsLauncherTest.NativeCommands[0] -eq 'docker info') 'Docker should be checked first.'
    Assert-LedsStartup ($global:LedsLauncherTest.NativeCommands[1] -match '^npm\.cmd --prefix .+ ci$') 'Client must use the lockfile.'
    Assert-LedsStartup ($global:LedsLauncherTest.NativeCommands[2] -match '^docker compose -f .+docker-compose\.dev\.yml up -d --wait --wait-timeout 90$') 'Expected to wait for the local Compose stack without replacing volumes.'
    Assert-LedsStartup ($global:LedsLauncherTest.Secrets.Count -eq 4) 'Three auth secrets and a separate local DevTools token must be created.'
    Assert-LedsStartup ($global:LedsLauncherTest.Started.Count -eq 4) 'Expected the three APIs and one client process.'
    Assert-LedsStartup ($global:LedsLauncherTest.Started[0].Command -match 'Leds\.Catalog\.Api --launch-profile http') 'Catalog launch profile changed.'
    Assert-LedsStartup ($global:LedsLauncherTest.Started[1].Command -match 'Leds\.Player\.Api --launch-profile http') 'Player launch profile changed.'
    Assert-LedsStartup ($global:LedsLauncherTest.Started[2].Command -match 'Leds\.GameEngine\.Api --launch-profile http') 'Game Engine launch profile changed.'
    Assert-LedsStartup ($global:LedsLauncherTest.Started[3].Command -match 'npm\.cmd run dev -- --host localhost --port 5173 --strictPort$') 'Vite must use the same fixed local origin as CORS.'

    foreach ($process in $global:LedsLauncherTest.Started) {
        Assert-LedsStartup ($process.FilePath -eq 'powershell.exe') 'Expected separate Windows PowerShell windows.'
        Assert-LedsStartup ($process.Environment -eq 'Development') 'Only Development may use these settings.'
        Assert-LedsStartup ($process.EngineDb -match '^Host=127\.0\.0\.1;Port=5432;Database=leds_game_engine;') 'Game Engine DB must stay local.'
        Assert-LedsStartup ($process.PlayerDb -match '^Host=127\.0\.0\.1;Port=5433;Database=leds_player;') 'Player DB must stay local.'
        Assert-LedsStartup ($process.CatalogDb -match '^Host=127\.0\.0\.1;Port=5434;Database=leds_catalog;') 'Catalog seeding must stay local.'
        Assert-LedsStartup ($process.RunsEnabled -eq 'true') 'The local launcher must enable normal traversals.'
        Assert-LedsStartup ($process.PublishHall -eq 'true') 'The local launcher must publish the Hall catalog.'
        Assert-LedsStartup ($process.Seed -eq 'false') 'Do not reintroduce the legacy catalog seed.'
        Assert-LedsStartup ($process.Cors -eq 'http://localhost:5173') 'Browser origin must match Vite.'
        Assert-LedsStartup ($process.DevTools -eq 'true' -and $process.ViteDevTools -eq 'true') 'Enable DevTools in API and browser.'
        Assert-LedsStartup ($process.ViteEngine -eq 'http://localhost:5187' -and $process.VitePlayer -eq 'http://localhost:5189') 'Browser APIs must target local URLs.'
        Assert-LedsStartup ($process.CatalogGateway -eq 'http://localhost:5193' -and $process.PlayerGateway -eq 'http://localhost:5189') 'Service gateways must target local URLs.'
        Assert-LedsStartup ($process.InternalKeyPairMatches) 'Internal caller and receiver must share one key.'
    }

    $endpoints = 'http://localhost:5193/health/live,http://localhost:5189/health/live,http://localhost:5187/health/live,http://localhost:5173/'
    Assert-LedsStartup (($global:LedsLauncherTest.Probed -join ',') -eq $endpoints) 'Expected HTTP readiness checks for every process.'
    Assert-LedsStartup ($env:ConnectionStrings__CatalogDb -eq 'Host=remote.invalid') 'Restore the parent shell connection string.'
    Assert-LedsStartup ($env:DOTNET_ENVIRONMENT -eq 'Production') 'Restore the parent shell .NET environment.'

    $devToken = $global:LedsLauncherTest.Secrets['DevTools:Token']
    Assert-LedsStartup ([Convert]::FromBase64String($devToken).Length -eq 32) 'The local DevTools token is a dedicated random key.'
    Assert-LedsStartup ($global:LedsLauncherTest.Started[2].DevToolsToken -eq $devToken) 'The Game Engine must receive the local DevTools token.'
    Assert-LedsStartup ([string]::IsNullOrEmpty($env:DevTools__Token)) 'The launcher must restore the parent process token.'

    $existingMfa = $global:LedsLauncherTest.Secrets['Authentication:MfaProtectionKey']
    & $startScript
    Assert-LedsStartup ($global:LedsLauncherTest.Secrets['Authentication:MfaProtectionKey'] -eq $existingMfa) 'Restart must not rotate the persisted MFA key.'
    Assert-LedsStartup ($global:LedsLauncherTest.Secrets['DevTools:Token'] -eq $devToken) 'Restart must not rotate the local DevTools token.'

    $global:LedsLauncherTest.NpmExitCode = 9
    $global:LedsLauncherTest.Started.Clear()
    $global:LedsLauncherTest.NativeCommands.Clear()
    $npmFailed = $false
    try { & $startScript } catch { $npmFailed = $_.Exception.Message -like 'npm ci failed*' }
    Assert-LedsStartup $npmFailed 'A failed npm ci must stop the launcher with a useful message.'
    Assert-LedsStartup ($global:LedsLauncherTest.Started.Count -eq 0 -and $global:LedsLauncherTest.NativeCommands.Count -eq 2) 'Do not start containers or windows after npm ci fails.'
}
finally {
    [Environment]::SetEnvironmentVariable('ConnectionStrings__CatalogDb', $previousDb, 'Process')
    [Environment]::SetEnvironmentVariable('DOTNET_ENVIRONMENT', $previousDotnetEnvironment, 'Process')
    [Environment]::SetEnvironmentVariable('DevTools__Token', $previousDevToolsToken, 'Process')
    [Environment]::SetEnvironmentVariable('GAME_ENGINE_DEVTOOLS_TOKEN', $previousDevToolsOverride, 'Process')
    Remove-Variable LedsLauncherTest -Scope Global
}

Write-Host 'Windows development launcher checks passed.' -ForegroundColor Green

# The failure case above intentionally sets LASTEXITCODE; report the test result to the CI host.
exit 0
