param(
    [switch]$Run,
    [switch]$SkipTest
)

$ErrorActionPreference = "Stop"
Get-Process DeskVolt -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 250
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$dist = Join-Path $root "dist"

if (-not (Test-Path $csc)) {
    throw "Cannot find the .NET Framework compiler: $csc"
}
if (-not (Test-Path (Join-Path $wpf "PresentationFramework.dll"))) {
    throw "Cannot find WPF reference assemblies: $wpf"
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null

$sources = Get-ChildItem (Join-Path $root "src") -Filter "*.cs" -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName }
if ($sources.Count -eq 0) { throw "No .cs files found under src" }

$arguments = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/langversion:5",
    "/out:$dist\DeskVolt.exe",
    "/resource:$root\ui.xaml,ui.xaml",
    "/win32icon:$root\assets\app.ico",
    "/win32manifest:$root\app.manifest",
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\WindowsBase.dll",
    "/r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Xaml.dll",
    "/r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Drawing.dll",
    "/r:System.dll",
    "/r:System.Core.dll"
) + $sources

Write-Host "Compiling DeskVolt ($($sources.Count) source files)..." -ForegroundColor Cyan
& $csc $arguments
if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit $LASTEXITCODE)" }

foreach ($doc in @("README.md", "THIRD_PARTY_NOTICES.md", "LICENSE", "CONTRIBUTING.md", "SECURITY.md", "CHANGELOG.md")) {
    $srcDoc = Join-Path $root $doc
    if (Test-Path $srcDoc) {
        Copy-Item $srcDoc $dist -Force
    }
}

if (-not $SkipTest) {
    Write-Host "Running self-test..." -ForegroundColor Cyan
    $process = Start-Process -FilePath (Join-Path $dist "DeskVolt.exe") -ArgumentList "--selftest" -Wait -PassThru
    $localAppData = [Environment]::GetFolderPath("LocalApplicationData")
    $selftestLog = Join-Path (Join-Path $localAppData "DeskVolt\logs") "selftest.log"
    if ($process.ExitCode -ne 0) {
        throw "Self-test failed (exit $($process.ExitCode)). See $selftestLog"
    }
    Write-Host "Self-test passed. Log: $selftestLog" -ForegroundColor Green
}

Write-Host "Output: $dist\DeskVolt.exe" -ForegroundColor Green
if ($Run) {
    Start-Process -FilePath (Join-Path $dist "DeskVolt.exe")
}
