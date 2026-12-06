$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host "1/4 Running unit tests..."
dotnet test --nologo
if ($LASTEXITCODE -ne 0) { throw "Tests failed" }

$appPub = Join-Path $root 'artifacts\app-publish'
$payloadDir = Join-Path $root 'src\GameBoost.Setup\Payload'
$payloadZip = Join-Path $payloadDir 'GameBoostPayload.zip'
$distDir = Join-Path $root 'dist'

Remove-Item $appPub, $payloadDir -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $payloadDir, $distDir | Out-Null

Write-Host "2/4 Publishing GameBoost (win-x64 self-contained)..."
dotnet publish src\GameBoost\GameBoost.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -o $appPub --nologo
if ($LASTEXITCODE -ne 0) { throw "GameBoost publish failed" }

Write-Host "3/4 Packing payload..."
Compress-Archive -Path (Join-Path $appPub '*') -DestinationPath $payloadZip -Force

Write-Host "4/4 Publishing GameBoost-Setup.exe..."
dotnet publish src\GameBoost.Setup\GameBoost.Setup.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -o $distDir --nologo
if ($LASTEXITCODE -ne 0) { throw "GameBoost.Setup publish failed" }

$setupExe = Join-Path $distDir 'GameBoost-Setup.exe'
$sizeMb = [math]::Round((Get-Item $setupExe).Length / 1MB, 1)
Write-Host "DONE: $setupExe ($sizeMb MB)"
