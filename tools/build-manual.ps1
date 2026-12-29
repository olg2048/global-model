param(
    [Parameter(Mandatory = $true)][string]$OutDir,
    [string]$SourceFilter = "16_*.md",
    [string]$PdfName = "Руководство_пользователя.pdf"
)

# Builds the user guide PDF from docs\16_*.md:
#   Markdown -> HTML (tools\md2html.ps1) -> PDF (headless Microsoft Edge).
# The PDF file name is fixed: "Руководство_пользователя.pdf".

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }

$source = Get-ChildItem (Join-Path $root "docs") -Filter $SourceFilter | Select-Object -First 1
if (-not $source) { Write-Host ("ERROR: manual source not found: docs\" + $SourceFilter); exit 1 }

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("gm-manual-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null

$html = Join-Path $tmp "manual.html"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\md2html.ps1") -Source $source.FullName -Out $html
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $html)) {
    Write-Host "ERROR: manual HTML build failed."
    Remove-Item $tmp -Recurse -Force
    exit 1
}

$edge = ""
$pf86 = ${env:ProgramFiles(x86)}
if ($pf86) { $edge = Join-Path $pf86 "Microsoft\Edge\Application\msedge.exe" }
if (-not $edge -or -not (Test-Path $edge)) {
    $edge = Join-Path $env:ProgramFiles "Microsoft\Edge\Application\msedge.exe"
}
if (-not (Test-Path $edge)) {
    Write-Host "ERROR: Microsoft Edge not found. It is required to build the PDF manual."
    Remove-Item $tmp -Recurse -Force
    exit 1
}

$pdf = Join-Path $OutDir $PdfName
$profile = Join-Path $tmp "edge-profile"
$uri = ([System.Uri]$html).AbsoluteUri

& $edge --headless=new --disable-gpu --no-pdf-header-footer --user-data-dir="$profile" --print-to-pdf="$pdf" $uri

# Edge returns before the PDF is fully written; wait for a stable file.
$deadline = (Get-Date).AddSeconds(90)
while ((Get-Date) -lt $deadline) {
    if (Test-Path $pdf) {
        $size = (Get-Item $pdf).Length
        if ($size -gt 10000) {
            Start-Sleep -Milliseconds 400
            if ((Get-Item $pdf).Length -eq $size) { break }
        }
    }
    Start-Sleep -Milliseconds 500
}

if (-not (Test-Path $pdf)) {
    Write-Host "ERROR: manual PDF build failed."
    Remove-Item $tmp -Recurse -Force
    exit 1
}
if ((Get-Item $pdf).Length -lt 10000) {
    Write-Host "ERROR: manual PDF looks empty."
    Remove-Item $tmp -Recurse -Force
    exit 1
}

Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "Manual PDF: $pdf"
