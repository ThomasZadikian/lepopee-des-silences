#Requires -Version 5.1

function New-LedsAuthenticationSecret {
    param(
        [Parameter(Mandatory = $true)]
        [int]$ByteLength
    )

    $bytes = New-Object byte[] $ByteLength
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $generator.GetBytes($bytes)
    }
    finally {
        $generator.Dispose()
    }

    return [Convert]::ToBase64String($bytes)
}

function Initialize-LedsPlayerAuthenticationSecrets {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RepositoryRoot
    )

    $projectPath = Join-Path $RepositoryRoot "services\player\src\Leds.Player.Api\Leds.Player.Api.csproj"
    $configuredSecrets = @(& dotnet user-secrets list --project $projectPath 2>$null)
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to read Player API development secrets. Ensure the .NET SDK is installed."
    }

    $secretDefinitions = @(
        @{ Name = "Authentication:MfaProtectionKey"; ByteLength = 32 },
        @{ Name = "Authentication:Jwt:SigningKey"; ByteLength = 48 },
        @{ Name = "Authentication:InternalServiceKey"; ByteLength = 32 }
    )
    $resolvedSecrets = @{}

    foreach ($definition in $secretDefinitions) {
        $escapedName = [Regex]::Escape($definition.Name)
        $configuredLine = $configuredSecrets |
            Where-Object { $_ -match "^$escapedName\s*=" } |
            Select-Object -First 1
        if ($configuredLine) {
            $resolvedSecrets[$definition.Name] = ($configuredLine -split "=", 2)[1].Trim()
            continue
        }

        $value = New-LedsAuthenticationSecret -ByteLength $definition.ByteLength
        & dotnet user-secrets set $definition.Name $value --project $projectPath | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Unable to persist development secret '$($definition.Name)'."
        }
        $resolvedSecrets[$definition.Name] = $value
    }

    # Child processes inherit these values. In particular, the Game Engine must validate
    # access tokens with the exact key used by the Player API to issue them.
    $env:Authentication__Jwt__SigningKey = $resolvedSecrets["Authentication:Jwt:SigningKey"]
    $env:Authentication__MfaProtectionKey = $resolvedSecrets["Authentication:MfaProtectionKey"]
    $env:PlayerGateway__InternalServiceKey = $resolvedSecrets["Authentication:InternalServiceKey"]
}

function Get-LedsLocalDevToolsToken {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RepositoryRoot
    )

    # Respect an intentionally configured override; never pass either value to Vite.
    if (-not [string]::IsNullOrWhiteSpace($env:GAME_ENGINE_DEVTOOLS_TOKEN)) {
        return $env:GAME_ENGINE_DEVTOOLS_TOKEN
    }
    if (-not [string]::IsNullOrWhiteSpace($env:DevTools__Token)) {
        return $env:DevTools__Token
    }

    $projectPath = Join-Path $RepositoryRoot "services\game-engine\src\Leds.GameEngine.Api\Leds.GameEngine.Api.csproj"
    $configuredSecrets = @(& dotnet user-secrets list --project $projectPath 2>$null)
    if ($LASTEXITCODE -ne 0) {
        throw 'Unable to read Game Engine development secrets.'
    }

    $configuredLine = $configuredSecrets |
        Where-Object { $_ -match '^DevTools:Token\s*=\s*\S' } |
        Select-Object -First 1
    if ($configuredLine) {
        return ($configuredLine -split '=', 2)[1].Trim()
    }

    $token = New-LedsAuthenticationSecret -ByteLength 32
    & dotnet user-secrets set 'DevTools:Token' $token --project $projectPath | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw 'Unable to persist the local DevTools token.'
    }
    return $token
}
