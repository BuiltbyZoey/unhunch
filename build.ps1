# Builds everything into the "publish" folder. Used on your PC and by GitHub Actions alike.
#   .\build.ps1                     test, then build the installer, the portable zip and the checksums
#   .\build.ps1 -Version 1.2.0      the same, with another version number
param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Test-Step($what) { if ($LASTEXITCODE -ne 0) { throw "$what failed. The messages above say why." } }

if (Test-Path publish) { Remove-Item publish -Recurse -Force }

Write-Host '1/4 Testing the timing rules'
dotnet test tests\Unhunch.Tests -c Release --nologo; Test-Step 'Testing'

Write-Host '2/4 Building the app'
$common = 'src\Unhunch.App', '-c', 'Release', '-r', 'win-x64', "-p:Version=$Version", '-p:DebugType=none', '-p:PublishSingleFile=true', '--nologo'
# For the installer: .NET is included, so people need nothing else.
dotnet publish @common --self-contained true -p:PublishReadyToRun=true -p:IncludeNativeLibrariesForSelfExtract=false -o publish\app; Test-Step 'Building'
# For the zip: small, and uses the .NET 10 Desktop Runtime already on the PC.
dotnet publish @common --self-contained false -o publish\portable; Test-Step 'Building the portable version'
Copy-Item LICENSE publish\app\LICENSE.txt
Copy-Item LICENSE publish\portable\LICENSE.txt

Write-Host '3/4 Making the zip and the installer'
Compress-Archive publish\portable\* "publish\Unhunch-$Version-portable-needs-dotnet10.zip"
$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 is needed to make the installer. Get it with: winget install JRSoftware.InnoSetup' }
& $iscc /Qp "/DAppVersion=$Version" "/DSourceDir=$PSScriptRoot\publish\app" installer\Unhunch.iss; Test-Step 'Making the installer'

Write-Host '4/4 Writing checksums'
$files = Get-ChildItem publish -File
$lines = $files | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower())  $($_.Name)" }
# Plain line endings, so the usual checking tools on any system can read it
[IO.File]::WriteAllText("$PSScriptRoot\publish\SHA256SUMS.txt", ($lines -join "`n") + "`n")
$files | ForEach-Object { '{0,8:N1} MB  {1}' -f ($_.Length / 1MB), $_.Name }
