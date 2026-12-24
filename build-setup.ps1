$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$distDir = Join-Path $root 'dist'
$pubDir = Join-Path $distDir 'publish'
$nsiPath = Join-Path $root 'installer\PrintPal.nsi'
$makensis = 'D:\Tools\NSIS\makensis.exe'

if (-not (Test-Path $makensis)) {
    $cmd = Get-Command makensis.exe -ErrorAction SilentlyContinue
    if ($cmd) { $makensis = $cmd.Source } else { throw "makensis.exe not found at $makensis" }
}

if (Test-Path $distDir) { Remove-Item $distDir -Recurse -Force }
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

Write-Host '1/3 Building HpM1132Studio.TwainWorker (Release win-x86)...'
dotnet build (Join-Path $root 'HpM1132Studio.TwainWorker\HpM1132Studio.TwainWorker.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'TwainWorker build failed' }

Write-Host '2/3 Publishing PrintPal (Release win-x64 self-contained)...'
dotnet publish (Join-Path $root 'HpM1132Studio\HpM1132Studio.csproj') -c Release -r win-x64 --self-contained true -p:Platform=x64 --no-restore -o $pubDir
if ($LASTEXITCODE -ne 0) { throw 'PrintPal publish failed' }

Write-Host '3/3 Building PrintPal-Setup.exe with NSIS...'
$nsiContent = Get-Content $nsiPath -Raw -Encoding UTF8
[System.IO.File]::WriteAllText($nsiPath, $nsiContent, [System.Text.UTF8Encoding]::new($true))

& $makensis /V2 $nsiPath
if ($LASTEXITCODE -ne 0) { throw 'NSIS makensis failed' }

$setupInfo = Get-Item (Join-Path $distDir 'PrintPal-Setup.exe')
Write-Host "Done: $($setupInfo.FullName) ($([Math]::Round($setupInfo.Length / 1MB, 2)) MB)"
