param([int]$Version = 0)

# Builds a user kit next to the release archive:
#   releases\GlobalModelConfigurator-kit-v<N>-<YYYY-MM-DD>.zip
# Contents: application, data, templates, empty projects/out, user guide PDF
# and a short user overview. No sources, tests or internal docs.
# The kit version follows the current release; build the release first.

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$releases = Join-Path $root "releases"
$templateKit = Join-Path $releases "template-kit"

function Fail($message) { Write-Host "ERROR: $message"; exit 1 }

Write-Host "[1/8] Check running application"
if (Get-Process gnrc-studio -ErrorAction SilentlyContinue) {
    Fail "gnrc-studio.exe is running. Close it and retry."
}

Write-Host "[2/8] Run tests"
& (Join-Path $root "generator\tests\run-tests.cmd")
if ($LASTEXITCODE -ne 0) { Fail "Tests failed. Kit is not built." }

Write-Host "[3/8] Build application"
& (Join-Path $root "generator\studio\build-studio.cmd")
if ($LASTEXITCODE -ne 0) { Fail "Build failed. Kit is not built." }

$studio = Join-Path $root "generator\studio"
foreach ($file in @("gnrc-studio.exe", "GeneratorLib.dll", "GnrcStudioLib.dll")) {
    if (-not (Test-Path (Join-Path $studio $file))) { Fail "Missing $file after build." }
}

Write-Host "[4/8] Detect version"
if (-not (Test-Path $releases)) { Fail "releases folder not found." }
if ($Version -le 0) {
    $max = 0
    Get-ChildItem $releases -Filter "GNRC-Studio-v*.zip" | ForEach-Object {
        if ($_.Name -match '^GNRC-Studio-v(\d+)-') {
            $n = [int]$matches[1]
            if ($n -gt $max) { $max = $n }
        }
    }
    if ($max -le 0) { Fail "No release found. Run build-release.cmd first or pass -Version." }
    $Version = $max
}
$release = Get-ChildItem $releases -Filter "GNRC-Studio-v$Version-*.zip" | Select-Object -First 1
if (-not $release) { Fail "Release v$Version not found. Build it first with build-release.cmd -Version $Version." }

$date = Get-Date -Format "yyyy-MM-dd"
$name = "GlobalModelConfigurator-kit-v$Version-$date"
$zip = Join-Path $releases "$name.zip"
if (Test-Path $zip) { Fail "Kit $name.zip already exists." }

Write-Host "[5/8] Build overview and manual"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "presentation\build.ps1") -Source (Join-Path $root "presentation\overview.md") -OutName overview.html
if ($LASTEXITCODE -ne 0) { Fail "Overview build failed." }
$overview = Join-Path $root "presentation\dist\overview.html"
if (-not (Test-Path $overview)) { Fail "Overview file not found." }

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("gm-kit-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null

$manualSource = Get-ChildItem (Join-Path $root "docs") -Filter "16_*.md" | Select-Object -First 1
if (-not $manualSource) { Fail "User guide (docs\16_*.md) not found." }
$manualHtml = Join-Path $tmp "manual.html"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\md2html.ps1") -Source $manualSource.FullName -Out $manualHtml
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $manualHtml)) { Fail "Manual HTML build failed." }

$edge = ""
$pf86 = ${env:ProgramFiles(x86)}
if ($pf86) { $edge = Join-Path $pf86 "Microsoft\Edge\Application\msedge.exe" }
if (-not $edge -or -not (Test-Path $edge)) {
    $edge = Join-Path $env:ProgramFiles "Microsoft\Edge\Application\msedge.exe"
}
if (-not (Test-Path $edge)) { Fail "Microsoft Edge not found. It is required to build the PDF manual." }

$manualPdf = Join-Path $tmp "Руководство_пользователя.pdf"
$profile = Join-Path $tmp "edge-profile"
$uri = ([System.Uri]$manualHtml).AbsoluteUri
& $edge --headless=new --disable-gpu --no-pdf-header-footer --user-data-dir="$profile" --print-to-pdf="$manualPdf" $uri

# Edge returns before the PDF is fully written; wait for a stable file.
$deadline = (Get-Date).AddSeconds(90)
while ((Get-Date) -lt $deadline) {
    if (Test-Path $manualPdf) {
        $size = (Get-Item $manualPdf).Length
        if ($size -gt 10000) {
            Start-Sleep -Milliseconds 400
            if ((Get-Item $manualPdf).Length -eq $size) { break }
        }
    }
    Start-Sleep -Milliseconds 500
}
if (-not (Test-Path $manualPdf)) { Fail "Manual PDF build failed." }
if ((Get-Item $manualPdf).Length -lt 10000) { Fail "Manual PDF looks empty." }

Write-Host "[6/8] Stage $name"
$stage = Join-Path $tmp $name
$dirs = @("generator\studio", "generator\data", "templates", "progects", "out", "docs", "presentation")
foreach ($dir in $dirs) { New-Item -ItemType Directory -Path (Join-Path $stage $dir) -Force | Out-Null }

Copy-Item (Join-Path $studio "gnrc-studio.exe") (Join-Path $stage "generator\studio")
Copy-Item (Join-Path $studio "GeneratorLib.dll") (Join-Path $stage "generator\studio")
Copy-Item (Join-Path $studio "GnrcStudioLib.dll") (Join-Path $stage "generator\studio")
Copy-Item (Join-Path $root "generator\data\ports.json") (Join-Path $stage "generator\data")
Copy-Item (Join-Path $root "generator\data\GNRC.xlsx") (Join-Path $stage "generator\data")
Copy-Item (Join-Path $root "templates\*.txt") (Join-Path $stage "templates")

Set-Content -Path (Join-Path $stage "progects\.keep") -Value "" -Encoding ASCII
Set-Content -Path (Join-Path $stage "out\.keep") -Value "" -Encoding ASCII
Copy-Item $manualPdf (Join-Path $stage "docs")
Copy-Item $overview (Join-Path $stage "presentation\Обзор.html")
Get-ChildItem (Join-Path $releases "template") -Filter *.cmd | Copy-Item -Destination $stage

$readme = Join-Path $templateKit "README.txt"
if (-not (Test-Path $readme)) { Fail "Kit README template not found: $readme" }
$text = [System.IO.File]::ReadAllText($readme, [System.Text.Encoding]::UTF8)
$text = $text.Replace("{{VERSION}}", "$Version").Replace("{{DATE}}", $date).Replace("{{NAME}}", $name)
[System.IO.File]::WriteAllText((Join-Path $stage "README.txt"), $text, (New-Object System.Text.UTF8Encoding($true)))

Write-Host "[7/8] Pack archive"
Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal
if (-not (Test-Path $zip)) { Fail "Archive failed." }

Write-Host "[8/8] Remove previous kits"
Get-ChildItem $releases -Filter "GlobalModelConfigurator-kit-*.zip" | Where-Object { $_.FullName -ne $zip } | Remove-Item -Force
Remove-Item $tmp -Recurse -Force

Write-Host ""
Write-Host "Kit built:"
Write-Host "  zip: $zip"
Write-Host ""
Write-Host "Add this row to releases\README.md:"
Write-Host "| v$Version | $date | ``$name.zip`` | (write what is new) |"
