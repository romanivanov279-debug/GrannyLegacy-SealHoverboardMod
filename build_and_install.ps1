param(
    [string]$GameDir = "$env:USERPROFILE\Downloads\Granny Legacy Offline v1.9.2"
)

$ErrorActionPreference = "Stop"
$projRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

# Find dotnet SDK (PATH or Unity Editor bundled SDK)
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source)
if (-not $dotnet -or -not (& $dotnet --list-sdks 2>$null)) {
    $unityDotnet = Get-ChildItem "C:\Program Files\Unity\Hub\Editor" -Filter "dotnet.exe" -Recurse -Depth 4 -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
    if ($unityDotnet) { $dotnet = $unityDotnet }
}
if (-not $dotnet) { throw "Could not locate a .NET SDK (install .NET SDK or Unity Editor)." }

Write-Host "Building GrannyLegacySealMod using $dotnet ..." -ForegroundColor Cyan
& $dotnet build "$projRoot\src\GrannyLegacySealMod.csproj" -c Release "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) { throw "Build failed!" }

# Generate WAV audio assets if missing
if (-not (Test-Path "$projRoot\Assets\Audio\chase_music.wav")) {
    Write-Host "Generating WAV audio assets..." -ForegroundColor Cyan
    & $dotnet run --project "$projRoot\Tools\AudioGen\AudioGen.csproj" -- "$projRoot\Assets\Audio"
    if ($LASTEXITCODE -ne 0) { throw "AudioGen failed!" }
}

$pluginDir = "$GameDir\BepInEx\plugins\GrannyLegacySealMod"
New-Item -ItemType Directory -Force -Path "$pluginDir\Audio" | Out-Null
Copy-Item "$projRoot\src\bin\Release\net6.0\GrannyLegacySealMod.dll" -Destination $pluginDir -Force
Copy-Item "$projRoot\Assets\Audio\*.wav" -Destination "$pluginDir\Audio" -Force

Write-Host "Installed successfully to: $pluginDir" -ForegroundColor Green
