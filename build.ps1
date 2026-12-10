param(
    [string]$PythonExe = $null
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root 'src'
$assets = Join-Path $root 'assets'
$build = Join-Path $root 'build'
$dist = Join-Path $root 'dist'
$stage = Join-Path $build 'portable'
$payload = Join-Path $build 'payload.zip'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'

function Fail($message) {
    Write-Host "BUILD FAILED: $message" -ForegroundColor Red
    exit 1
}

function Check-Exit($what) {
    if ($LASTEXITCODE -ne 0) {
        Fail "$what failed with exit code $LASTEXITCODE"
    }
}

$version = (Get-Content (Join-Path $root 'VERSION') -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') {
    Fail "VERSION must contain a semantic version like 1.0.0, got '$version'"
}

if (-not (Test-Path $csc)) {
    Fail "csc.exe not found at $csc"
}

if ($PythonExe) {
    $python = (Resolve-Path $PythonExe).Path
} else {
    $python = (Get-Command python.exe -ErrorAction SilentlyContinue).Source
}
if (-not $python) {
    Fail "python.exe not found; pass -PythonExe or put Python 3.12 x64 on PATH"
}
$python = (Resolve-Path $python).Path
$pythonRoot = Split-Path $python
$pythonw = Join-Path $pythonRoot 'pythonw.exe'
foreach ($required in @($python, $pythonw, (Join-Path $pythonRoot 'python312.dll'))) {
    if (-not (Test-Path $required)) {
        Fail "missing Python file: $required"
    }
}

$pyCheck = & $python -c "import sys; print('%d.%d' % sys.version_info[:2]); print(1 if sys.maxsize > 2**32 else 0)"
Check-Exit 'Python version check'
if (($pyCheck[0] -ne '3.12') -or ($pyCheck[1] -ne '1')) {
    Fail "Python 3.12 x64 is required; found $($pyCheck[0]) x64=$($pyCheck[1])"
}

$pillowCheck = & $python -c "import PIL; from PIL import features; print(PIL.__version__); print(1 if features.check('webp') else 0)"
Check-Exit 'Pillow check'
$pillowVersion = $pillowCheck[0]
$pillowWebp = $pillowCheck[1]
if ($pillowWebp -ne '1') {
    Fail "Pillow does not support WebP"
}
$pillowDist = Join-Path $pythonRoot "Lib\site-packages\pillow-$pillowVersion.dist-info"
if (-not (Test-Path $pillowDist)) {
    Fail "Pillow dist-info not found: $pillowDist"
}

Write-Host "Python:  $python"
Write-Host "Pillow:  $pillowVersion"
Write-Host "Version: $version"
Write-Host "Cleaning build and dist..."
if (Test-Path $build) {
    Remove-Item $build -Recurse -Force
}
if (Test-Path $dist) {
    Remove-Item $dist -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $build, $dist, $stage | Out-Null

Write-Host "Staging portable Python..."
$rootFiles = @(
    'python.exe',
    'pythonw.exe',
    'python312.dll',
    'python3.dll',
    'vcruntime140.dll',
    'vcruntime140_1.dll'
)
foreach ($name in $rootFiles) {
    $source = Join-Path $pythonRoot $name
    if (Test-Path $source) {
        Copy-Item $source (Join-Path $stage $name) -Force
    }
}

Copy-Item (Join-Path $pythonRoot 'DLLs') (Join-Path $stage 'DLLs') -Recurse -Force
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'Lib') | Out-Null
Get-ChildItem (Join-Path $pythonRoot 'Lib') -Force |
    Where-Object { $_.Name -ne 'site-packages' } |
    Copy-Item -Destination (Join-Path $stage 'Lib') -Recurse -Force

$site = Join-Path $stage 'Lib\site-packages'
New-Item -ItemType Directory -Force -Path $site | Out-Null
Copy-Item (Join-Path $pythonRoot 'Lib\site-packages\PIL') (Join-Path $site 'PIL') -Recurse -Force
Copy-Item $pillowDist (Join-Path $site "pillow-$pillowVersion.dist-info") -Recurse -Force

Get-ChildItem $stage -Recurse -Directory -Filter '__pycache__' |
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
foreach ($unused in @('ensurepip', 'idlelib', 'tkinter', 'venv', 'lib2to3', 'pydoc_data', 'turtledemo', 'test')) {
    $path = Join-Path $stage "Lib\$unused"
    if (Test-Path $path) {
        Remove-Item $path -Recurse -Force
    }
}

Write-Host "Copying application and notices..."
Copy-Item (Join-Path $src 'convert_webp.py') $stage -Force
Copy-Item (Join-Path $src 'config.json') $stage -Force
Copy-Item (Join-Path $src 'README.md') $stage -Force
Copy-Item (Join-Path $src 'THIRD_PARTY_LICENSES.txt') $stage -Force
Copy-Item (Join-Path $assets 'app.ico') $stage -Force
Copy-Item (Join-Path $root 'LICENSE') $stage -Force
Copy-Item (Join-Path $root 'THIRD_PARTY_NOTICES.md') $stage -Force
Copy-Item (Join-Path $root 'VERSION') $stage -Force
Copy-Item (Join-Path $root 'LICENSES') (Join-Path $stage 'LICENSES') -Recurse -Force
Copy-Item (Join-Path $pythonRoot 'LICENSE.txt') (Join-Path $stage 'PYTHON_LICENSE.txt') -Force

$versionInfo = Join-Path $build 'VersionInfo.cs'
$versionText = @"
using System.Reflection;

[assembly: AssemblyTitle("WebP to JPEG/PNG")]
[assembly: AssemblyProduct("WebP to JPEG/PNG")]
[assembly: AssemblyCompany("hataewi")]
[assembly: AssemblyCopyright("Copyright (c) 2026 hataewi")]
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyFileVersion("$version.0")]
"@
Set-Content -Path $versionInfo -Value $versionText -Encoding UTF8

Write-Host "Building Uninstall.exe..."
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ `
    "/out:$stage\Uninstall.exe" `
    "/win32icon:$assets\app.ico" `
    "/r:$fw\System.Windows.Forms.dll" `
    "/r:$fw\System.Drawing.dll" `
    (Join-Path $src 'setup\Uninstall.cs') `
    (Join-Path $src 'setup\Common.cs') `
    $versionInfo
Check-Exit 'Uninstall.exe compile'

Write-Host "Smoke-testing portable runtime..."
& "$stage\python.exe" -E -s -B -c "import sys, PIL; from PIL import features; print(sys.prefix); print(PIL.__file__); print(int(features.check('webp')))"
Check-Exit 'portable Python smoke test'

Write-Host "Running converter self-tests with portable runtime..."
& "$stage\python.exe" -E -s -B (Join-Path $root 'tests\selftest.py') `
    --python "$stage\python.exe" `
    --converter "$stage\convert_webp.py" `
    --workdir (Join-Path $build 'selftest-temp')
Check-Exit 'converter self-tests'

Write-Host "Creating payload.zip..."
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $payload -CompressionLevel Optimal -Force

Write-Host "Building Setup.exe..."
$setup = Join-Path $dist "WebPToJpegPng-Setup-$version.exe"
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ `
    "/out:$setup" `
    "/win32icon:$assets\app.ico" `
    "/resource:$payload,Payload.zip" `
    "/r:$fw\System.Windows.Forms.dll" `
    "/r:$fw\System.Drawing.dll" `
    "/r:$fw\System.IO.Compression.dll" `
    (Join-Path $src 'setup\Setup.cs') `
    (Join-Path $src 'setup\Common.cs') `
    $versionInfo
Check-Exit 'Setup.exe compile'

$hash = (Get-FileHash $setup -Algorithm SHA256).Hash
$sums = Join-Path $dist 'SHA256SUMS.txt'
"$hash  $(Split-Path $setup -Leaf)" | Set-Content -Path $sums -Encoding ASCII

$info = Get-Item $setup
$payloadInfo = Get-Item $payload
Write-Host ""
Write-Host "DONE"
Write-Host ("Setup:   {0}" -f $setup)
Write-Host ("Size:    {0:N1} MB" -f ($info.Length / 1MB))
Write-Host ("Payload: {0:N1} MB" -f ($payloadInfo.Length / 1MB))
Write-Host ("SHA256:  {0}" -f $hash)
Write-Host ("Sums:    {0}" -f $sums)
