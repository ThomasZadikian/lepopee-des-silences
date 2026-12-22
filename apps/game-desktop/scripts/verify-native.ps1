param([string]$Godot = 'godot', [switch]$ExportWindows)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ge 7) { $PSNativeCommandUseErrorActionPreference = $true }
$project = Split-Path -Parent $PSScriptRoot
$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('iw-native-check-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $logDir | Out-Null
Push-Location $project
try {
    & $Godot --headless --editor --import --path $project
    if ($LASTEXITCODE -ne 0) { throw 'Godot import failed' }
    & dotnet build InfiniteWay.csproj -m:1
    if ($LASTEXITCODE -ne 0) { throw '.NET build failed' }

    function Assert-GameSmoke($Mode, $Expected, $Scene = $null) {
        $log = Join-Path $logDir "$Mode.log"
        $args = @('--headless', '--path', $project, '--quit-after', '600', '--log-file', $log)
        if ($Scene) { $args += $Scene }
        $args += @('--', "--$Mode")
        & $Godot @args
        if ($LASTEXITCODE -ne 0) { throw "$Mode exit $LASTEXITCODE. See $log" }
        foreach ($marker in $Expected) {
            if (!(Test-Path -LiteralPath $log) -or !(Select-String -Quiet -LiteralPath $log -SimpleMatch $marker)) {
                throw "$Mode did not produce '$marker'. See $log"
            }
        }
    }
    Assert-GameSmoke 'title-smoke' @('TITLE_SMOKE_OK','PROLOGUE_SAVE_OK')
    Assert-GameSmoke 'camp-smoke' @('CAMP_SMOKE_OK','RUN_CHECKPOINT_OK')
    Assert-GameSmoke 'prologue-smoke' @('CAMP_SMOKE_OK','TEMPLE_SMOKE_OK')
    Assert-GameSmoke 'desktop-flow-smoke' @('CAMP_SMOKE_OK','TEMPLE_SMOKE_OK','DESKTOP_FLOW_OK')
    Assert-GameSmoke 'palace-smoke' @('PALACE_GEOMETRY_OK')
    Assert-GameSmoke 'training-smoke' @('INFINITE_WAY_TRAINING_SMOKE_OK')

    if ($ExportWindows) {
        $build = Join-Path $project 'release'
        New-Item -ItemType Directory -Path $build -Force | Out-Null
        $exe = Join-Path $build 'InfiniteWay.exe'
        & $Godot --headless --path $project --export-release 'Windows Desktop' $exe
        if ($LASTEXITCODE -ne 0) { throw 'Windows export failed' }
        foreach ($path in @($exe,(Join-Path $build 'InfiniteWay.pck'),(Join-Path $build 'data_InfiniteWay_windows_x86_64/InfiniteWay.dll'))) {
            if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing $path" }
        }
    }
}
finally { Pop-Location }
