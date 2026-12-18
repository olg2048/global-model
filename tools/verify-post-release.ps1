param(
    [int]$Version = 0,
    [string]$DDrive = "D:\D\GlobalModelConfigurator",
    [string]$Password = ""
)

# Обязательная проверка после релиза, комплекта и синхронизации D:\D.
# Проверяет архивы в releases, их копии в D:\D, пример example_Stender и запуск приложения.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$releases = Join-Path $root "releases"

function Fail([string]$message) {
    Write-Host ("POST-RELEASE VERIFY FAILED: " + $message)
    exit 1
}

if ($Version -le 0) {
    $max = 0
    Get-ChildItem -LiteralPath $releases -Filter "GlobalModelConfigurator-v*.zip" | ForEach-Object {
        if ($_.Name -match '^GlobalModelConfigurator-v(\d+)-') {
            $n = [int]$matches[1]
            if ($n -gt $max) { $max = $n }
        }
    }
    $Version = $max
}
if ($Version -le 0) { Fail "no release found" }

$rel = Get-ChildItem -LiteralPath $releases -Filter "GlobalModelConfigurator-v$Version-*.zip" | Where-Object { $_.Name -notmatch 'USER-KIT' } | Select-Object -First 1
$kit = Get-ChildItem -LiteralPath $releases -Filter "GlobalModelConfigurator-USER-KIT-v$Version-*" | Where-Object { $_.Extension -in @(".7z", ".zip") } | Select-Object -First 1
if ($null -eq $rel) { Fail ("release archive v$Version not found in releases") }
if ($null -eq $kit) { Fail ("kit archive v$Version not found in releases") }
if (-not $Password -and $env:GM_KIT_PASSWORD) { $Password = $env:GM_KIT_PASSWORD }
if ($kit.Extension -eq ".7z" -and -not $Password) { Fail "kit archive is encrypted .7z; pass -Password or set GM_KIT_PASSWORD" }

& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\verify-release.ps1") -Zip $rel.FullName
if ($LASTEXITCODE -ne 0) { Fail "release archive verification failed" }
$oldKitPassword = $env:GM_KIT_PASSWORD
if ($Password) { $env:GM_KIT_PASSWORD = $Password }
try {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\verify-release.ps1") -Zip $kit.FullName
    $kitVerifyExit = $LASTEXITCODE
} finally {
    if ($null -eq $oldKitPassword) { Remove-Item Env:GM_KIT_PASSWORD -ErrorAction SilentlyContinue }
    else { $env:GM_KIT_PASSWORD = $oldKitPassword }
}
if ($kitVerifyExit -ne 0) { Fail "kit archive verification failed" }

foreach ($item in @($rel, $kit)) {
    $copy = Join-Path (Join-Path $DDrive "releases") $item.Name
    if (-not (Test-Path -LiteralPath $copy)) { Fail ("D:\D copy missing: " + $item.Name) }
    $h1 = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
    $h2 = (Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash
    if ($h1 -ne $h2) { Fail ("D:\D copy differs: " + $item.Name) }
}

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("verify-post-release-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null
$proc = $null
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($rel.FullName, $tmp)
    $readme = [System.IO.File]::ReadAllText((Join-Path $tmp "README.txt"), [System.Text.Encoding]::UTF8)
    if ($readme -notmatch "должны быть созданы в АСУСИМ") { Fail "README has no ASUSIM devices requirement" }

    $exe = Join-Path $tmp "GlobalModelConfigurator.exe"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $tmp -PassThru
    Start-Sleep -Seconds 3
    $proc.Refresh()
    if ($proc.HasExited) { Fail "application exited after start" }
    if ($proc.MainWindowTitle -notmatch "GlobalModelConfigurator") { Fail ("unexpected window title: " + $proc.MainWindowTitle) }
    if (-not (Test-Path -LiteralPath (Join-Path $tmp "progects\example_Stender.xlsx"))) { Fail "initial example_Stender project was not copied" }
    $proc.CloseMainWindow() | Out-Null
    Start-Sleep -Milliseconds 800
    if (-not $proc.HasExited) { $proc.Kill() }
} finally {
    if ($null -ne $proc -and -not $proc.HasExited) { try { $proc.Kill() } catch { } }
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host ("POST-RELEASE VERIFY OK: v$Version (Stender example, encrypted kit, D:\D copies match)")
exit 0
