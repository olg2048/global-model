param(
    [int]$Version = 0,
    [string]$Notes = ""
)

# Публикация последнего комплекта FOR-USER в публичную ветку updates репозитория.
# Ветка хранит только один последний выпуск (latest.json + архив), поэтому при
# каждой публикации ветка обновляется force-push. Приложение читает
# https://raw.githubusercontent.com/olg2048/global-model/updates/latest.json.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$releases = Join-Path $root "releases"

function Fail([string]$message) { Write-Host ("PUBLISH UPDATES FAILED: " + $message); exit 1 }

if (-not (Test-Path -LiteralPath $releases)) { Fail "releases folder not found" }
if ($Version -le 0) {
    $max = 0
    Get-ChildItem -LiteralPath $releases -Filter "GlobalModelConfigurator-FOR-USER-v*.zip" | ForEach-Object {
        if ($_.Name -match '^GlobalModelConfigurator-FOR-USER-v(\d+)-') {
            $n = [int]$matches[1]
            if ($n -gt $max) { $max = $n }
        }
    }
    $Version = $max
}
if ($Version -le 0) { Fail "no FOR-USER kit found" }

$zip = Get-ChildItem -LiteralPath $releases -Filter "GlobalModelConfigurator-FOR-USER-v$Version-*.zip" | Select-Object -First 1
if ($null -eq $zip) { Fail ("FOR-USER archive v$Version not found") }

$date = Get-Date -Format "yyyy-MM-dd"
if ($zip.Name -match '-v\d+-(\d{4}-\d{2}-\d{2})\.zip$') { $date = $matches[1] }

if ([string]::IsNullOrWhiteSpace($Notes)) {
    $readme = Join-Path $releases "README.md"
    if (Test-Path -LiteralPath $readme) {
        $line = Get-Content -LiteralPath $readme -Encoding UTF8 |
            Where-Object { $_ -match ("^\|\s*v" + $Version + "\s*\|") -and ($_ -match "FOR-USER") } |
            Select-Object -First 1
        if ($null -ne $line) {
            $cols = $line -split '\|'
            if ($cols.Length -ge 5) { $Notes = $cols[4].Trim() }
        }
    }
}
if ($Notes -match '^(.+?); GlobalModelConfigurator') { $Notes = $matches[1].Trim() }
if ([string]::IsNullOrWhiteSpace($Notes)) { $Notes = "Обновление v$Version" }

$hash = (Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash.ToUpperInvariant()
$rawBase = "https://raw.githubusercontent.com/olg2048/global-model/updates/"
$latest = [ordered]@{
    version = [int]$Version
    date = $date
    file = $zip.Name
    url = $rawBase + $zip.Name
    sha256 = $hash
    notes = $Notes
} | ConvertTo-Json

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("gm-updates-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null
try {
    Copy-Item -LiteralPath $zip.FullName -Destination (Join-Path $tmp $zip.Name)
    [System.IO.File]::WriteAllText((Join-Path $tmp "latest.json"), $latest,
        (New-Object System.Text.UTF8Encoding($false)))

    $remote = ""
    try { $remote = (& git -C $root remote get-url origin).Trim() } catch { }
    if ([string]::IsNullOrWhiteSpace($remote)) { $remote = "https://github.com/olg2048/global-model.git" }

    & git -C $tmp init -q
    if ($LASTEXITCODE -ne 0) { Fail "git init failed" }
    & git -C $tmp checkout -q -b updates
    if ($LASTEXITCODE -ne 0) { Fail "git checkout updates failed" }
    & git -C $tmp add latest.json $zip.Name
    if ($LASTEXITCODE -ne 0) { Fail "git add failed" }
    & git -C $tmp -c user.name="GlobalModelConfigurator" -c user.email="updates@localhost" commit -q -m "Publish v$Version"
    if ($LASTEXITCODE -ne 0) { Fail "git commit failed" }
    & git -C $tmp push --force $remote "HEAD:refs/heads/updates"
    if ($LASTEXITCODE -ne 0) { Fail "git push updates failed" }

    Write-Host ("PUBLISHED: v$Version -> updates branch")
    Write-Host ("  file: " + $zip.Name)
    Write-Host ("  sha256: " + $hash)
    Write-Host ("  latest: " + $rawBase + "latest.json")

    $ok = $false
    $checkUrl = "https://api.github.com/repos/olg2048/global-model/contents/latest.json?ref=updates&t=" + [DateTime]::UtcNow.Ticks
    for ($i = 0; $i -lt 4 -and -not $ok; $i++) {
        try {
            $resp = Invoke-WebRequest -UseBasicParsing -Uri $checkUrl -Headers @{ Accept = "application/vnd.github.raw"; "User-Agent" = "GlobalModelConfigurator" } -TimeoutSec 20
            $body = $resp.Content; if ($body -is [byte[]]) { $body = [System.Text.Encoding]::UTF8.GetString($body) }
            if ($resp.StatusCode -eq 200 -and ($body -match ('"version"s*:s*' + $Version))) { $ok = $true; break }
        } catch { }
        Start-Sleep -Seconds 2
    }
    if ($ok) { Write-Host "RAW CHECK OK" } else { Write-Host "RAW CHECK WARN: latest.json is not available yet (try again later)" }
} finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
