param(
    [int]$Version = 0,
    [string]$Password = "",
    [string]$SevenZip = ""
)

# Builds a protected user kit next to the release archive:
#   releases\GlobalModelConfigurator-USER-KIT-v<N>-<YYYY-MM-DD>.7z
# The archive is encrypted with 7z/AES-256 (encrypted headers). The password is
# set at build time via prompt, -Password or GM_KIT_PASSWORD; it is never stored
# in the repository, README or release notes.
# Contents: application, data, templates, empty projects/out, user guide PDF
# and a short user overview. No sources, tests or internal docs.
# The kit version follows the current release; build the release first.

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$releases = Join-Path $root "releases"
$templateKit = Join-Path $releases "layout-kit"
. (Join-Path $root "tools\sevenzip.ps1")

function Fail($message) { Write-Host "ERROR: $message"; exit 1 }

Write-Host "[1/8] Check running application"
if (Get-Process GlobalModelConfigurator -ErrorAction SilentlyContinue) {
    Fail "GlobalModelConfigurator.exe is running. Close it and retry."
}
if (Get-Process KtsRunner -ErrorAction SilentlyContinue) {
    Fail "KtsRunner.exe is running. Close it and retry."
}

if (-not $Password -and $env:GM_KIT_PASSWORD) { $Password = $env:GM_KIT_PASSWORD }
if (-not $Password) {
    $secure = Read-Host "Password for encrypted USER-KIT (AES-256)" -AsSecureString
    $bstr = [System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { $Password = [System.Runtime.InteropServices.Marshal]::PtrToStringAuto($bstr) }
    finally { [System.Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}
if ([string]::IsNullOrEmpty($Password)) { Fail "Kit password is required. Set -Password or GM_KIT_PASSWORD." }
if ($Password.Length -lt 8) { Fail "Kit password must be at least 8 characters." }
$sevenZipExe = Find-SevenZip -Root $root -Explicit $SevenZip
if (-not $sevenZipExe) { Fail "7-Zip not found. Install 7-Zip or set GM_7Z." }

Write-Host "[2/8] Run tests"
& (Join-Path $root "generator\tests\run-tests.cmd")
if ($LASTEXITCODE -ne 0) { Fail "Tests failed. Kit is not built." }

Write-Host "[3/8] Build application"
& (Join-Path $root "generator\configurator\build-configurator.cmd")
if ($LASTEXITCODE -ne 0) { Fail "Build failed. Kit is not built." }

$configurator = Join-Path $root "generator\configurator"
foreach ($file in @("GlobalModelConfigurator.exe", "GeneratorLib.dll", "ConfiguratorLib.dll")) {
    if (-not (Test-Path (Join-Path $configurator $file))) { Fail "Missing $file after build." }
}

& (Join-Path $root "kts-runner\build-kts-runner.cmd")
if ($LASTEXITCODE -ne 0) { Fail "KTsRunner build failed. Kit is not built." }
$ktsRunner = Join-Path $root "kts-runner"
foreach ($file in @("KtsRunner.exe", "example_Stender.KTs.tsv", "example_Stender.devices.tsv", "README.md")) {
    if (-not (Test-Path (Join-Path $ktsRunner $file))) { Fail "Missing kts-runner\$file after build." }
}

Write-Host "[4/8] Detect version"
if (-not (Test-Path $releases)) { Fail "releases folder not found." }
if ($Version -le 0) {
    $max = 0
    Get-ChildItem $releases -Filter "GlobalModelConfigurator-v*.zip" | ForEach-Object {
        if ($_.Name -match '^GlobalModelConfigurator-v(\d+)-') {
            $n = [int]$matches[1]
            if ($n -gt $max) { $max = $n }
        }
    }
    if ($max -le 0) { Fail "No release found. Run build-release.cmd first or pass -Version." }
    $Version = $max
}
$release = Get-ChildItem $releases -Filter "GlobalModelConfigurator-v$Version-*.zip" | Where-Object { $_.Name -notmatch 'USER-KIT' } | Select-Object -First 1
if (-not $release) { Fail "Release v$Version not found. Build it first with build-release.cmd -Version $Version." }

$date = Get-Date -Format "yyyy-MM-dd"
$name = "GlobalModelConfigurator-USER-KIT-v$Version-$date"
$archive = Join-Path $releases "$name.7z"
if (Test-Path $archive) { Fail "Kit $name.7z already exists." }

Write-Host "[5/8] Build overview and manual"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "presentation\build.ps1") -Source (Join-Path $root "presentation\overview.md") -OutName overview.html
if ($LASTEXITCODE -ne 0) { Fail "Overview build failed." }
$overview = Join-Path $root "presentation\dist\overview.html"
if (-not (Test-Path $overview)) { Fail "Overview file not found." }

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("gm-kit-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null

$manualDir = Join-Path $tmp "manual"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\build-manual.ps1") -OutDir $manualDir
if ($LASTEXITCODE -ne 0) { Fail "Manual PDF build failed." }
$manualPdf = Join-Path $manualDir "Руководство_пользователя.pdf"
if (-not (Test-Path $manualPdf)) { Fail "Manual PDF not found." }
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\build-manual.ps1") -OutDir $manualDir -SourceFilter "24_*.md" -PdfName "Руководство_по_шаблонам.pdf"
if ($LASTEXITCODE -ne 0) { Fail "Template guide PDF build failed." }
$templateManualPdf = Join-Path $manualDir "Руководство_по_шаблонам.pdf"
if (-not (Test-Path $templateManualPdf)) { Fail "Template guide PDF not found." }

Write-Host "[6/8] Stage $name"
$stage = Join-Path $tmp $name
$dirs = @("generator\data", "templates", "progects", "out", "docs", "presentation", "kts-runner")
foreach ($dir in $dirs) { New-Item -ItemType Directory -Path (Join-Path $stage $dir) -Force | Out-Null }

# Application and libraries live in the distribution root; the app finds the
# package root by generator\data\ports.json.
Copy-Item (Join-Path $configurator "GlobalModelConfigurator.exe") $stage
Copy-Item (Join-Path $configurator "GeneratorLib.dll") $stage
Copy-Item (Join-Path $configurator "ConfiguratorLib.dll") $stage
Copy-Item (Join-Path $root "generator\data\ports.json") (Join-Path $stage "generator\data")
Copy-Item (Join-Path $root "generator\data\GNRC.xlsx") (Join-Path $stage "generator\data")
Copy-Item (Join-Path $root "templates\*.txt") (Join-Path $stage "templates")

# KTsRunner: autonomous model check by KTs document, with device emulation.
Copy-Item (Join-Path $ktsRunner "KtsRunner.exe") (Join-Path $stage "kts-runner")
Copy-Item (Join-Path $ktsRunner "example_Stender.KTs.tsv") (Join-Path $stage "kts-runner")
Copy-Item (Join-Path $ktsRunner "example_Stender.devices.tsv") (Join-Path $stage "kts-runner")
Copy-Item (Join-Path $ktsRunner "README.md") (Join-Path $stage "kts-runner\README.txt")

# User example: technology scheme, FB implementation, test sheet and project.
$examples = Join-Path $root "examples"
if (-not (Test-Path $examples)) { Fail "Examples folder not found: $examples" }
New-Item -ItemType Directory -Path (Join-Path $stage "examples") -Force | Out-Null
Get-ChildItem $examples -Directory | ForEach-Object {
    Copy-Item -Path $_.FullName -Destination (Join-Path $stage "examples") -Recurse
}

Set-Content -Path (Join-Path $stage "progects\.keep") -Value "" -Encoding ASCII
Set-Content -Path (Join-Path $stage "out\.keep") -Value "" -Encoding ASCII
Copy-Item $manualPdf (Join-Path $stage "docs")
Copy-Item $templateManualPdf (Join-Path $stage "docs")
Copy-Item $overview (Join-Path $stage "presentation\Обзор.html")

$readme = Join-Path $templateKit "README.txt"
if (-not (Test-Path $readme)) { Fail "Kit README template not found: $readme" }
$text = [System.IO.File]::ReadAllText($readme, [System.Text.Encoding]::UTF8)
$text = $text.Replace("{{VERSION}}", "$Version").Replace("{{DATE}}", $date).Replace("{{NAME}}", $name)
[System.IO.File]::WriteAllText((Join-Path $stage "README.txt"), $text, (New-Object System.Text.UTF8Encoding($true)))

Write-Host "[7/8] Pack encrypted archive (7z, AES-256, encrypted headers)"
# Pack the folder contents, not the folder itself: Explorer already creates
# a folder named after the archive, so this avoids double nesting.
Push-Location $stage
try {
    $packLog = & $sevenZipExe a -t7z -m0=lzma2 -mx=9 -mhe=on "-p$Password" $archive "*" 2>&1
    $packExit = $LASTEXITCODE
} finally {
    Pop-Location
}
if ($packExit -ne 0 -or -not (Test-Path -LiteralPath $archive)) {
    Remove-Item -LiteralPath $archive -Force -ErrorAction SilentlyContinue
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    Fail ("Archive failed: " + ($packLog -join " "))
}

Write-Host "[7/8] Verify encrypted kit archive on example_Stender"
$oldKitPassword = $env:GM_KIT_PASSWORD
$env:GM_KIT_PASSWORD = $Password
try {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\verify-release.ps1") -Zip $archive
    $verifyExit = $LASTEXITCODE
} finally {
    if ($null -eq $oldKitPassword) { Remove-Item Env:GM_KIT_PASSWORD -ErrorAction SilentlyContinue }
    else { $env:GM_KIT_PASSWORD = $oldKitPassword }
}
if ($verifyExit -ne 0) {
    Remove-Item -LiteralPath $archive -Force -ErrorAction SilentlyContinue
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    Fail "Kit archive verification failed. Kit is not built."
}

Write-Host "[8/8] Remove previous kits"
Get-ChildItem $releases -Filter "GlobalModelConfigurator-USER-KIT-*.7z" | Where-Object { $_.FullName -ne $archive } | Remove-Item -Force
Get-ChildItem $releases -Filter "GlobalModelConfigurator-USER-KIT-*.zip" | Remove-Item -Force
Remove-Item $tmp -Recurse -Force

Write-Host ""
Write-Host "Kit built (encrypted 7z/AES-256, password not saved):"
Write-Host "  archive: $archive"
Write-Host ""
Write-Host "Add this row to releases\README.md:"
Write-Host "| v$Version | $date | ``$name.7z`` | (write what is new) |"
