param(
    [Parameter(Mandatory=$true)]
    [string]$WavPath
)

$ErrorActionPreference = "Stop"
if (-not (Test-Path $WavPath)) { throw "File not found: $WavPath" }
if ([System.IO.Path]::GetExtension($WavPath).ToLower() -ne ".wav") {
    throw "Please provide a 16-bit PCM .wav file!"
}

$dest = "$env:USERPROFILE\Downloads\Granny Legacy Offline v1.9.2\BepInEx\plugins\GrannyLegacySealMod\Audio\custom_chase.wav"
Copy-Item $WavPath -Destination $dest -Force
Write-Host "Custom chase music installed! -> $dest" -ForegroundColor Green
Write-Host "Delete custom_chase.wav to restore the built-in funny circus chase music." -ForegroundColor Yellow
