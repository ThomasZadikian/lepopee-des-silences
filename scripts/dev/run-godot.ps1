param([string]$Godot = $env:GODOT4_MONO, [switch]$Verify)
$ErrorActionPreference = 'Stop'
# Report native exit codes using the stage-specific diagnostics below.
$PSNativeCommandUseErrorActionPreference = $false

if ([string]::IsNullOrWhiteSpace($Godot)) {
    $candidate = Get-Command -Name @('godot-mono', 'godot') -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($candidate) { $Godot = $candidate.Source }
}
if ([string]::IsNullOrWhiteSpace($Godot)) {
    throw 'Godot .NET introuvable. Definissez GODOT4_MONO avec le chemin du fichier Godot .NET _console.exe, puis relancez VS Code.'
}
if (-not (Get-Command -Name 'dotnet' -CommandType Application -ErrorAction SilentlyContinue)) {
    throw 'SDK .NET introuvable. Installez la version indiquee dans global.json.'
}

$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$project = Join-Path $root 'apps/game-desktop'
Push-Location -LiteralPath $root
try {
    $version = & $Godot --version
    if ($LASTEXITCODE -ne 0 -or "$version" -notmatch '(?i)^4\.8\.stable\.mono\b') {
        throw 'Ce projet attend Godot 4.8 stable .NET, pas la version standard.'
    }
    & $Godot --headless --editor --import --path $project
    if ($LASTEXITCODE -ne 0) { throw 'Echec de l''import des ressources.' }
    & dotnet build (Join-Path $project 'InfiniteWay.csproj') --nologo '-m:1' '-nr:false' --disable-build-servers
    if ($LASTEXITCODE -ne 0) { throw 'Echec de la compilation C#.' }

    if ($Verify) {
        & $Godot --headless --path $project --quit-after 600 '--' --desktop-flow-smoke
    } else {
        & $Godot --path $project
    }
    if ($LASTEXITCODE -ne 0) { throw "Godot s'est termine avec le code $LASTEXITCODE." }
}
finally { Pop-Location }
