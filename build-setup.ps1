$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$distDir = Join-Path $root 'dist'
$pubDir = Join-Path $distDir 'publish'
$setupDir = Join-Path $distDir 'setup'
$payloadZip = Join-Path $root 'PrintPal.Installer\payload.zip'

if (Test-Path $distDir) { Remove-Item $distDir -Recurse -Force }
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }

Write-Host '1/4 Building HpM1132Studio.TwainWorker (Release win-x86)...'
dotnet build (Join-Path $root 'HpM1132Studio.TwainWorker\HpM1132Studio.TwainWorker.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'TwainWorker build failed' }

Write-Host '2/4 Publishing PrintPal (Release win-x64 self-contained)...'
dotnet publish (Join-Path $root 'HpM1132Studio\HpM1132Studio.csproj') -c Release -r win-x64 --self-contained true -p:Platform=x64 --no-restore -o $pubDir
if ($LASTEXITCODE -ne 0) { throw 'PrintPal publish failed' }

Write-Host '3/4 Packing payload.zip...'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($pubDir, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host '4/4 Publishing PrintPal-Setup.exe...'
dotnet publish (Join-Path $root 'PrintPal.Installer\PrintPal.Installer.csproj') -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true --no-restore -o $setupDir
if ($LASTEXITCODE -ne 0) { throw 'Installer publish failed' }

Copy-Item (Join-Path $setupDir 'PrintPal-Setup.exe') (Join-Path $distDir 'PrintPal-Setup.exe') -Force
Remove-Item $payloadZip -Force

$setupInfo = Get-Item (Join-Path $distDir 'PrintPal-Setup.exe')
Write-Host "Done: $($setupInfo.FullName) ($([Math]::Round($setupInfo.Length / 1MB, 2)) MB)"
