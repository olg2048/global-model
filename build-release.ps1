param([int]$Version = 0)

# Builds a release of GlobalModelConfigurator:
#   releases\GlobalModelConfigurator-RELEASE-v<N>-<YYYY-MM-DD>.zip   ready-to-run distribution
# Only the archive is kept. The staging folder is temporary and removed after packing.
# Version N = max existing release + 1, unless -Version is given. Date = build day.
# The distribution contains runtime files and user documentation only:
# no source code, no internal project documentation.

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$releases = Join-Path $root "releases"
$template = Join-Path $releases "layout"

function Fail($message) { Write-Host "ERROR: $message"; exit 1 }

Write-Host "[1/7] Check running application"
if (Get-Process GlobalModelConfigurator -ErrorAction SilentlyContinue) {
    Fail "GlobalModelConfigurator.exe is running. Close it and retry."
}
if (Get-Process KtsRunner -ErrorAction SilentlyContinue) {
    Fail "KtsRunner.exe is running. Close it and retry."
}

Write-Host "[2/7] Run tests"
& (Join-Path $root "generator\tests\run-tests.cmd")
if ($LASTEXITCODE -ne 0) { Fail "Tests failed. Release is not built." }

Write-Host "[3/7] Build application"
& (Join-Path $root "generator\configurator\build-configurator.cmd")
if ($LASTEXITCODE -ne 0) { Fail "Build failed. Release is not built." }

$configurator = Join-Path $root "generator\configurator"
foreach ($file in @("GlobalModelConfigurator.exe", "GeneratorLib.dll", "ConfiguratorLib.dll")) {
    if (-not (Test-Path (Join-Path $configurator $file))) { Fail "Missing $file after build." }
}

& (Join-Path $root "kts-runner\build-kts-runner.cmd")
if ($LASTEXITCODE -ne 0) { Fail "KTsRunner build failed. Release is not built." }
$ktsRunner = Join-Path $root "kts-runner"
foreach ($file in @("KtsRunner.exe", "example_Stender.KTs.tsv", "example_Stender.devices.tsv", "README.md")) {
    if (-not (Test-Path (Join-Path $ktsRunner $file))) { Fail "Missing kts-runner\$file after build." }
}

Write-Host "[4/7] Check generated C# in ASUSIM"
$checkBook = Join-Path $root "progects/GNRC.xlsx"
$checkSource = "ЦК201"
if (-not (Test-Path -LiteralPath $checkBook)) {
    $checkBook = Join-Path $root "reference/ЦК201/GNRC.xlsx"
    $checkSource = "ЦК201 (reference)"
}
if (-not (Test-Path -LiteralPath $checkBook)) {
    $checkBook = Join-Path $root "examples/example_Stender/example_Stender.xlsx"
    $checkSource = "example_Stender"
}
if (-not (Test-Path -LiteralPath $checkBook)) { Fail "Workbook for ASUSIM check not found." }
Write-Host ("  source: " + $checkSource)
$checkOut = Join-Path ([System.IO.Path]::GetTempPath()) ("gm-asusim-" + [guid]::NewGuid().ToString("N") + ".txt")
$genExe = Join-Path $root "generator/runner/model-gen.exe"
if (-not (Test-Path -LiteralPath $genExe)) { Fail "model-gen.exe not found." }
$genLog = & $genExe --gnrc $checkBook --templates (Join-Path $root "templates") --out $checkOut 2>&1
if ($LASTEXITCODE -ne 0) { Fail ("C# generation for ASUSIM check failed: " + ($genLog -join " ")) }
if (($genLog -join " ") -match "ОШИБКА|ERROR") { Fail ("C# generation reported errors: " + ($genLog -join " ")) }
if (-not (Test-Path -LiteralPath $checkOut)) { Fail "Generated file for ASUSIM check not found." }
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools/check-asusim.ps1") -InputFile $checkOut
if ($LASTEXITCODE -ne 0) { Fail "ASUSIM check failed. Release is not built." }
Remove-Item -LiteralPath $checkOut -Force -ErrorAction SilentlyContinue

Write-Host "[5/7] Detect version"
if (-not (Test-Path $releases)) { New-Item -ItemType Directory -Path $releases | Out-Null }
if ($Version -le 0) {
    $max = 0
    Get-ChildItem $releases | ForEach-Object {
        if ($_.Name -match '^GlobalModelConfigurator-(?:RELEASE-)?v(\d+)-') {
            $n = [int]$matches[1]
            if ($n -gt $max) { $max = $n }
        }
    }
    $Version = $max + 1
}
$date = Get-Date -Format "yyyy-MM-dd"
$name = "GlobalModelConfigurator-RELEASE-v$Version-$date"
$zip = Join-Path $releases "$name.zip"
if (Test-Path $zip) { Fail "Release $name.zip already exists." }

Write-Host "[6/7] Stage $name (temporary)"
$stageRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("gnrc-release-" + [guid]::NewGuid().ToString("N"))
$stage = Join-Path $stageRoot $name
$dirs = @(
    "generator\data",
    "templates",
    "progects",
    "out",
    "docs",
    "kts-runner"
)
foreach ($dir in $dirs) { New-Item -ItemType Directory -Path (Join-Path $stage $dir) -Force | Out-Null }

# Application and libraries live in the distribution root; the app finds the
# package root by generator\data\ports.json.
Copy-Item (Join-Path $configurator "GlobalModelConfigurator.exe") $stage
Copy-Item (Join-Path $configurator "GeneratorLib.dll") $stage
Copy-Item (Join-Path $configurator "ConfiguratorLib.dll") $stage
Set-Content -Path (Join-Path $stage "version.txt") -Value "$Version" -Encoding ASCII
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

# User documentation only: the PDF user guide. Internal docs (architecture,
# plan, problems, source map, tests) describe the source code and are not shipped.
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\build-manual.ps1") -OutDir (Join-Path $stage "docs")
if ($LASTEXITCODE -ne 0) { Fail "User guide PDF build failed." }
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\build-manual.ps1") -OutDir (Join-Path $stage "docs") -SourceFilter "24_*.md" -PdfName "Руководство_по_шаблонам.pdf"
if ($LASTEXITCODE -ne 0) { Fail "Template guide PDF build failed." }
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\build-manual.ps1") -OutDir (Join-Path $stage "docs") -SourceFilter "28_*.md" -PdfName "Наладка_через_GMC_Live_и_АСУСИМ.pdf"
if ($LASTEXITCODE -ne 0) { Fail "Commissioning guide PDF build failed." }

# Keep empty folders in the archive.
Set-Content -Path (Join-Path $stage "progects\.keep") -Value "" -Encoding ASCII
Set-Content -Path (Join-Path $stage "out\.keep") -Value "" -Encoding ASCII

# Root files of the distribution (README.txt).
if (Test-Path $template) {
    foreach ($item in Get-ChildItem $template -File) {
        $target = Join-Path $stage $item.Name
        if ($item.Extension -eq ".txt") {
            $text = [System.IO.File]::ReadAllText($item.FullName, [System.Text.Encoding]::UTF8)
            $text = $text.Replace("{{VERSION}}", "$Version").Replace("{{DATE}}", $date).Replace("{{NAME}}", $name)
            [System.IO.File]::WriteAllText($target, $text, (New-Object System.Text.UTF8Encoding($true)))
        } else {
            Copy-Item $item.FullName $target
        }
    }
}

Write-Host "[7/7] Pack archive"
# Compress-Archive marks Cyrillic names with the UTF-8 flag, so Windows Explorer shows them correctly.
# Pack the folder contents, not the folder itself: Explorer already creates a
# folder named after the archive, so this avoids double nesting.
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
Remove-Item $stageRoot -Recurse -Force
if (-not (Test-Path $zip)) { Fail "Archive failed." }

Write-Host "[6/7] Verify archive on example_Stender"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\verify-release.ps1") -Zip $zip
if ($LASTEXITCODE -ne 0) {
    Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue
    Fail "Release archive verification failed. Release is not built."
}

# Keep only the current release: remove previous archives and legacy release folders.
Get-ChildItem $releases -Filter "GlobalModelConfigurator-RELEASE-v*.zip" | Where-Object { $_.FullName -ne $zip } | Remove-Item -Force
Get-ChildItem $releases -Filter "GlobalModelConfigurator-v*.zip" | Remove-Item -Force
Get-ChildItem $releases -Directory | Where-Object { $_.Name -match '^GlobalModelConfigurator-(?:RELEASE-)?v\d+-' } | Remove-Item -Recurse -Force
Get-ChildItem $releases -Filter "GNRC-Studio-v*.zip" | Remove-Item -Force
Get-ChildItem $releases -Directory | Where-Object { $_.Name -match '^GNRC-Studio-v\d+-' } | Remove-Item -Recurse -Force

Write-Host ""
Write-Host "Release built:"
Write-Host "  zip: $zip"
Write-Host ""
Write-Host "Add this row to releases\README.md:"
Write-Host "| v$Version | $date | ``$name.zip`` | (write what is new) |"
