param(
    [string]$GameDirectory = (Join-Path $PSScriptRoot '../../apps/game-desktop/release')
)

$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'Infinite Way : ce lanceur ouvre uniquement le jeu Windows x64.'
}

if (-not (Test-Path -LiteralPath $GameDirectory -PathType Container)) {
    throw 'Le jeu Windows doit etre extrait avant de le lancer. Indiquez son dossier avec -GameDirectory.'
}
$root = (Get-Item -LiteralPath $GameDirectory).FullName
$binary = Join-Path $root 'InfiniteWay.exe'
$required = @(
    $binary,
    (Join-Path $root 'InfiniteWay.pck'),
    (Join-Path $root 'data_InfiniteWay_windows_x86_64/InfiniteWay.dll'),
    (Join-Path $root 'data_InfiniteWay_windows_x86_64/coreclr.dll')
)
foreach ($file in $required) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "Archive Windows incomplete : $([System.IO.Path]::GetFileName($file)) manque. Extrayez tout le ZIP au meme endroit."
    }
}

# No browser, dev server, Docker or URL fallback.
Start-Process -FilePath $binary -WorkingDirectory $root
