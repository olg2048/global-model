param()

# Builds a release of Gnrc Studio:
#   releases\GNRC-Studio-v<N>-<YYYY-MM-DD>\      ready-to-run distribution
#   releases\GNRC-Studio-v<N>-<YYYY-MM-DD>.zip   same folder, for transfer
# Version N = max existing release + 1. Date = build day.

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$releases = Join-Path $root "releases"
$template = Join-Path $releases "template"

function Fail($message) { Write-Host "ERROR: $message"; exit 1 }

Write-Host "[1/6] Check running application"
if (Get-Process gnrc-studio -ErrorAction SilentlyContinue) {
    Fail "gnrc-studio.exe is running. Close it and retry."
}

Write-Host "[2/6] Run tests"
& (Join-Path $root "generator\tests\run-tests.cmd")
if ($LASTEXITCODE -ne 0) { Fail "Tests failed. Release is not built." }

Write-Host "[3/6] Build application"
& (Join-Path $root "generator\studio\build-studio.cmd")
if ($LASTEXITCODE -ne 0) { Fail "Build failed. Release is not built." }

$studio = Join-Path $root "generator\studio"
foreach ($file in @("gnrc-studio.exe", "GeneratorLib.dll", "GnrcStudioLib.dll")) {
    if (-not (Test-Path (Join-Path $studio $file))) { Fail "Missing $file after build." }
}

Write-Host "[4/6] Detect version"
if (-not (Test-Path $releases)) { New-Item -ItemType Directory -Path $releases | Out-Null }
$max = 0
Get-ChildItem $releases -Directory | ForEach-Object {
    if ($_.Name -match '^GNRC-Studio-v(\d+)-') {
        $n = [int]$matches[1]
        if ($n -gt $max) { $max = $n }
    }
}
$version = $max + 1
$date = Get-Date -Format "yyyy-MM-dd"
$name = "GNRC-Studio-v$version-$date"
$stage = Join-Path $releases $name
if (Test-Path $stage) { Fail "Release folder $name already exists." }

Write-Host "[5/6] Stage $name"
$dirs = @(
    "generator\studio",
    "generator\data",
    "templates",
    "progects",
    "out",
    "docs"
)
foreach ($dir in $dirs) { New-Item -ItemType Directory -Path (Join-Path $stage $dir) -Force | Out-Null }

Copy-Item (Join-Path $studio "gnrc-studio.exe") (Join-Path $stage "generator\studio")
Copy-Item (Join-Path $studio "GeneratorLib.dll") (Join-Path $stage "generator\studio")
Copy-Item (Join-Path $studio "GnrcStudioLib.dll") (Join-Path $stage "generator\studio")
Copy-Item (Join-Path $root "generator\data\ports.json") (Join-Path $stage "generator\data")
Copy-Item (Join-Path $root "generator\data\GNRC.xlsx") (Join-Path $stage "generator\data")
Copy-Item (Join-Path $root "templates\*.txt") (Join-Path $stage "templates")
Copy-Item (Join-Path $root "docs\*.md") (Join-Path $stage "docs")
Copy-Item (Join-Path $root "README.md") $stage

# Keep empty folders in the archive and in git.
Set-Content -Path (Join-Path $stage "progects\.keep") -Value "" -Encoding ASCII
Set-Content -Path (Join-Path $stage "out\.keep") -Value "" -Encoding ASCII

# Root files of the distribution (README.txt, start.cmd, ...).
if (Test-Path $template) {
    foreach ($item in Get-ChildItem $template -File) {
        $target = Join-Path $stage $item.Name
        if ($item.Extension -eq ".txt") {
            $text = [System.IO.File]::ReadAllText($item.FullName, [System.Text.Encoding]::UTF8)
            $text = $text.Replace("{{VERSION}}", "$version").Replace("{{DATE}}", $date).Replace("{{NAME}}", $name)
            [System.IO.File]::WriteAllText($target, $text, (New-Object System.Text.UTF8Encoding($true)))
        } else {
            Copy-Item $item.FullName $target
        }
    }
}

Write-Host "[6/6] Pack archive"
$zip = "$stage.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
# Compress-Archive marks Cyrillic names with the UTF-8 flag, so Windows Explorer shows them correctly.
Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal
if (-not (Test-Path $zip)) { Fail "Archive failed." }

Write-Host ""
Write-Host "Release built:"
Write-Host "  folder: $stage"
Write-Host "  zip:    $zip"
Write-Host ""
Write-Host "Add this row to releases\README.md:"
Write-Host "| v$version | $date | ``$name.zip`` | (write what is new) |"
