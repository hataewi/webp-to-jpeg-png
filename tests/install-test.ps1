param(
    [Parameter(Mandatory = $true)]
    [string]$SetupPath,
    [string]$InstallDir = ""
)

$ErrorActionPreference = 'Stop'

$setup = (Resolve-Path $SetupPath).Path
$repoRoot = Split-Path -Parent $PSScriptRoot
$expectedVersion = (Get-Content (Join-Path $repoRoot 'VERSION') -Raw).Trim()
$expectedDisplayName = 'WebP to JPEG/PNG (context menu)'
$expectedMenuText = 'Convert WEBP to JPEG/PNG'
$menuKey = 'HKCU:\Software\Classes\SystemFileAssociations\.webp\shell\WebpToJpegPng'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\WebpToJpegPng'

if (-not $InstallDir) {
    $InstallDir = Join-Path $env:TEMP ("WebpToJpegPng-test-" + [guid]::NewGuid().ToString('N'))
}
$testRoot = Join-Path $env:TEMP ("WebpToJpegPng-testdata-" + [guid]::NewGuid().ToString('N'))
$fixtures = Join-Path $testRoot 'fixtures'

function Remove-RegistryTree([string]$path) {
    if (Test-Path $path) {
        Remove-Item $path -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function Wait-ForRemoval([string]$path, [int]$seconds = 20) {
    $deadline = (Get-Date).AddSeconds($seconds)
    while ((Test-Path $path) -and ((Get-Date) -lt $deadline)) {
        Start-Sleep -Milliseconds 500
    }
}

function Cleanup {
    try {
        $uninstaller = Join-Path $InstallDir 'Uninstall.exe'
        if (Test-Path $uninstaller) {
            $p = Start-Process -FilePath $uninstaller -ArgumentList '/S' -Wait -PassThru
        }
    } catch {
    }
    Wait-ForRemoval $InstallDir 5
    if (Test-Path $InstallDir) {
        Remove-Item $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    Remove-RegistryTree $menuKey
    Remove-RegistryTree $uninstallKey
    if (Test-Path $testRoot) {
        Remove-Item $testRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function Invoke-Setup([string]$TargetDir) {
    $dirArg = '/DIR="{0}"' -f $TargetDir
    return Start-Process -FilePath $setup -ArgumentList @('/S', $dirArg) -Wait -PassThru
}

try {
    $guardDir = Join-Path $testRoot 'existing-dir'
    New-Item -ItemType Directory -Force -Path $guardDir | Out-Null
    Set-Content -Path (Join-Path $guardDir 'keep.txt') -Value 'keep me' -Encoding UTF8
    Set-Content -Path (Join-Path $guardDir 'pythonw.exe') -Value 'not really python' -Encoding ASCII
    $guard = Invoke-Setup $guardDir
    if ($guard.ExitCode -eq 0) { throw "installer accepted an unrelated non-empty directory" }
    if (-not (Test-Path (Join-Path $guardDir 'keep.txt'))) { throw "installer deleted files in an unrelated directory" }
    if ((Get-Content -Raw (Join-Path $guardDir 'keep.txt')).Trim() -ne 'keep me') { throw "installer changed files in an unrelated directory" }
    if (Test-Path (Join-Path $guardDir 'Uninstall.exe')) { throw "installer wrote into an unrelated directory" }
    Write-Host "PASS: unrelated directory guard"

    Write-Host "Installing $setup to $InstallDir ..."
    $install = Invoke-Setup $InstallDir
    if ($install.ExitCode -ne 0) {
        throw "installer exited with code $($install.ExitCode)"
    }

    foreach ($name in @('pythonw.exe', 'python.exe', 'convert_webp.py', 'Uninstall.exe', 'config.json', 'LICENSE', 'THIRD_PARTY_NOTICES.md')) {
        if (-not (Test-Path (Join-Path $InstallDir $name))) {
            throw "missing installed file: $name"
        }
    }

    $key = Get-Item $menuKey
    if ($key.GetValue('') -ne $expectedMenuText) { throw "wrong default menu text" }
    if ($key.GetValue('MUIVerb') -ne $expectedMenuText) { throw "wrong MUIVerb" }
    if ($key.GetValue('MultiSelectModel') -ne 'Player') { throw "wrong MultiSelectModel" }
    if ($key.GetValue('Icon') -notlike '*app.ico') { throw "wrong Icon value" }
    $command = (Get-Item (Join-Path $menuKey 'command')).GetValue('')
    if ($command -notmatch 'pythonw\.exe') { throw "command does not use pythonw.exe" }
    if ($command -notmatch 'convert_webp\.py') { throw "command does not use convert_webp.py" }

    $un = Get-Item $uninstallKey
    if ($un.GetValue('DisplayName') -ne $expectedDisplayName) { throw "wrong DisplayName" }
    if ($un.GetValue('DisplayVersion') -ne $expectedVersion) { throw "wrong DisplayVersion" }
    if ($un.GetValue('UninstallString') -notmatch 'Uninstall\.exe') { throw "wrong UninstallString" }
    if ($un.GetValue('NoModify') -ne 1) { throw "wrong NoModify" }

    New-Item -ItemType Directory -Force -Path $fixtures | Out-Null
    $fixtureScript = Join-Path $testRoot 'make-fixtures.py'
    $fixtureCode = @'
from pathlib import Path
from PIL import Image

p = Path(r"__FIXTURES__")
Image.new("RGB", (40, 30), (200, 20, 20)).save(p / "opaque.webp", "WEBP", quality=90)
im = Image.new("RGBA", (40, 30), (0, 0, 0, 0))
im.putpixel((5, 5), (0, 255, 0, 255))
im.save(p / "alpha.webp", "WEBP", quality=90)
'@
    $fixtureCode = $fixtureCode.Replace('__FIXTURES__', $fixtures.Replace('\', '\\'))
    Set-Content -Path $fixtureScript -Value $fixtureCode -Encoding UTF8
    & (Join-Path $InstallDir 'python.exe') -E -s -B $fixtureScript
    if ($LASTEXITCODE -ne 0) { throw "fixture creation failed" }

    $logDir = Join-Path $InstallDir 'logs'
    & (Join-Path $InstallDir 'python.exe') -E -s -B `
        (Join-Path $InstallDir 'convert_webp.py') `
        --no-ui --log $logDir `
        (Join-Path $fixtures 'opaque.webp') `
        (Join-Path $fixtures 'alpha.webp')
    if ($LASTEXITCODE -ne 0) { throw "installed converter failed" }

    if (-not (Test-Path (Join-Path $fixtures 'opaque.jpg'))) { throw "opaque.jpg was not created" }
    if (-not (Test-Path (Join-Path $fixtures 'alpha.png'))) { throw "alpha.png was not created" }

    Write-Host "Uninstalling..."
    $uninstall = Start-Process -FilePath (Join-Path $InstallDir 'Uninstall.exe') -ArgumentList '/S' -Wait -PassThru
    if ($uninstall.ExitCode -ne 0) {
        throw "uninstaller exited with code $($uninstall.ExitCode)"
    }
    Wait-ForRemoval $InstallDir 40
    if (Test-Path $InstallDir) { throw "install directory was not removed" }
    if (Test-Path $menuKey) { throw "context-menu key was not removed" }
    if (Test-Path $uninstallKey) { throw "uninstall key was not removed" }

    Write-Host "PASS: install, registry, conversion, and uninstall"
    exit 0
} catch {
    Write-Host "FAIL: $_" -ForegroundColor Red
    $log = Join-Path $env:TEMP 'WebpToJpegPng-setup.log'
    if (Test-Path $log) {
        Write-Host "--- WebpToJpegPng setup/uninstall log ---"
        Get-Content $log -Tail 60
    }
    exit 1
} finally {
    Cleanup
}
