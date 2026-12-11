# build.ps1 - render deck.md into a self-contained HTML presentation.
# ASCII-only on purpose: Windows PowerShell 5.1 reads .ps1 as ANSI without BOM.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File presentation\build.ps1

param(
    [string]$Source   = (Join-Path $PSScriptRoot 'deck.md'),
    [string]$Template = (Join-Path $PSScriptRoot 'template.html'),
    [string]$Style    = (Join-Path $PSScriptRoot 'style.css'),
    [string]$OutDir   = (Join-Path $PSScriptRoot 'dist'),
    [string]$OutName  = 'deck.html'
)

$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Read-Utf8([string]$path) {
    return [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8)
}

function Esc([string]$text) {
    if ($null -eq $text) { return '' }
    $t = $text
    $t = $t.Replace('&', '&amp;')
    $t = $t.Replace('<', '&lt;')
    $t = $t.Replace('>', '&gt;')
    $t = $t -replace '&lt;br\s*/?&gt;', '<br>'
    $t = $t -replace '\*\*(.+?)\*\*', '<b>$1</b>'
    return $t
}

function ImageTag([string]$path, [string]$alt) {
    $full = Join-Path $PSScriptRoot $path
    if (-not (Test-Path $full)) { return '<p>Image not found: ' + (Esc $path) + '</p>' }
    $bytes = [System.IO.File]::ReadAllBytes($full)
    $b64 = [System.Convert]::ToBase64String($bytes)
    $ext = [System.IO.Path]::GetExtension($full).ToLowerInvariant()
    $mime = 'image/png'
    if ($ext -eq '.svg') { $mime = 'image/svg+xml' }
    elseif ($ext -eq '.jpg' -or $ext -eq '.jpeg') { $mime = 'image/jpeg' }
    return '<img class="slide-image" src="data:' + $mime + ';base64,' + $b64 + '" alt="' + (Esc $alt) + '">'
}

function Close-List($open, $sb) {
    if ($open.Value) { [void]$sb.AppendLine('      </ul>'); $open.Value = $false }
}

function Close-Card($open, $sb) {
    if ($open.Value) { [void]$sb.AppendLine('      </div>'); $open.Value = $false }
}

function Close-Container($name, $sb) {
    if ($name.Value -ne '') { [void]$sb.AppendLine('    </div>'); $name.Value = '' }
}

function Flush-Table($rows, $sb) {
    if ($rows.Count -eq 0) { return }
    [void]$sb.AppendLine('    <table>')
    $isHeader = $true
    foreach ($cells in $rows) {
        $tag = if ($isHeader) { 'th' } else { 'td' }
        $line = '      <tr>'
        foreach ($c in $cells) { $line = $line + '<' + $tag + '>' + (Esc $c) + '</' + $tag + '>' }
        $line = $line + '</tr>'
        [void]$sb.AppendLine($line)
        $isHeader = $false
    }
    [void]$sb.AppendLine('    </table>')
    $rows.Clear()
}

function Render-Slide([string]$chunk) {
    $lines = $chunk -split "`n"
    $layout = ''
    $kicker = ''
    $content = New-Object System.Collections.ArrayList
    $head = $true
    foreach ($ln in $lines) {
        $t = $ln.Trim()
        if ($head) {
            if ($t -eq '') { continue }
            if ($t -match '^layout\s*:\s*(.+)$') { $layout = $Matches[1].Trim(); continue }
            if ($t -match '^kicker\s*:\s*(.+)$') { $kicker = $Matches[1].Trim(); continue }
            $head = $false
        }
        [void]$content.Add($ln)
    }
    if ($kicker -eq '' -and $content.Count -eq 0) { return '' }

    $cls = 'slide'
    if ($layout -eq 'title') { $cls = 'slide title-slide' }

    $sb = New-Object System.Text.StringBuilder
    [void]$sb.AppendLine('  <section class="' + $cls + '">')
    if ($kicker -ne '') { [void]$sb.AppendLine('    <div class="kicker">' + (Esc $kicker) + '</div>') }

    $listOpen = $false
    $cardOpen = $false
    $container = ''
    $table = New-Object System.Collections.ArrayList

    foreach ($rawLine in $content) {
        $t = $rawLine.Trim()

        if ($table.Count -gt 0 -and -not $t.StartsWith('|')) {
            Flush-Table $table $sb
        }
        if ($t -eq '') { continue }

        if ($t -match '^:::\s*cards\s+(\d+)\s*$') {
            Close-List ([ref]$listOpen) $sb
            Close-Card ([ref]$cardOpen) $sb
            Close-Container ([ref]$container) $sb
            [void]$sb.AppendLine('    <div class="grid g' + $Matches[1] + '">')
            $container = 'grid'
            continue
        }
        if ($t -match '^:::\s*(nums|steps)\s*$') {
            Close-List ([ref]$listOpen) $sb
            Close-Card ([ref]$cardOpen) $sb
            Close-Container ([ref]$container) $sb
            $wrap = if ($Matches[1] -eq 'nums') { 'num-big' } else { 'steps' }
            [void]$sb.AppendLine('    <div class="' + $wrap + '">')
            $container = $Matches[1]
            continue
        }
        if ($t -match '^:::\s*$') {
            Close-List ([ref]$listOpen) $sb
            Close-Card ([ref]$cardOpen) $sb
            Close-Container ([ref]$container) $sb
            continue
        }
        if ($t -match '^::\s*card\s+(.+)$') {
            Close-List ([ref]$listOpen) $sb
            Close-Card ([ref]$cardOpen) $sb
            $title = $Matches[1]
            [void]$sb.AppendLine('      <div class="card"><h3>' + (Esc $title) + '</h3>')
            $cardOpen = $true
            continue
        }
        if ($t -match '^::\s*num\s+(.+?)\s*\|\s*(.+)$') {
            $v = $Matches[1]
            $l = $Matches[2]
            [void]$sb.AppendLine('      <div class="num"><div class="v">' + (Esc $v) + '</div><div class="l">' + (Esc $l) + '</div></div>')
            continue
        }
        if ($t -match '^::\s*step\s+(\S+?)\s*\|\s*(.+?)\s*\|\s*(.+)$') {
            $n = $Matches[1]
            $h = $Matches[2]
            $d = $Matches[3]
            [void]$sb.AppendLine('      <div class="step"><div class="n">' + (Esc $n) + '</div><h4>' + (Esc $h) + '</h4><p>' + (Esc $d) + '</p></div>')
            continue
        }
        if ($t -match '^::\s*sub\s+(.+)$') {
            [void]$sb.AppendLine('    <div class="sub">' + (Esc $Matches[1]) + '</div>')
            continue
        }
        if ($t -match '^::\s*meta\s+(.+)$') {
            [void]$sb.AppendLine('    <div class="meta">' + (Esc $Matches[1]) + '</div>')
            continue
        }
        if ($t -eq ':: rule') {
            [void]$sb.AppendLine('    <div class="rule"></div>')
            continue
        }

        if ($t -match '^!\[(.*?)\]\((.+?)\)$') {
            Close-List ([ref]$listOpen) $sb
            Close-Card ([ref]$cardOpen) $sb
            $alt = $Matches[1]
            $path = $Matches[2]
            [void]$sb.AppendLine('    ' + (ImageTag $path $alt))
            continue
        }

        if ($t -match '^#{1,6}\s+(.+)$') {
            Close-List ([ref]$listOpen) $sb
            $text = $Matches[1]
            $tag = if ($layout -eq 'title') { 'h1' } else { 'h2' }
            [void]$sb.AppendLine('    <' + $tag + '>' + (Esc $text) + '</' + $tag + '>')
            continue
        }

        if ($t -match '^-\s+(.*)$') {
            $item = $Matches[1]
            $liClass = ''
            if ($item -match '^!ok\s+(.*)$') { $liClass = ' class="ok"'; $item = $Matches[1] }
            elseif ($item -match '^!warn\s+(.*)$') { $liClass = ' class="warn"'; $item = $Matches[1] }
            if (-not $listOpen) { [void]$sb.AppendLine('      <ul>'); $listOpen = $true }
            [void]$sb.AppendLine('        <li' + $liClass + '>' + (Esc $item) + '</li>')
            continue
        }

        if ($t -match '^>\s*(.*)$') {
            Close-List ([ref]$listOpen) $sb
            Close-Card ([ref]$cardOpen) $sb
            $text = $Matches[1]
            $boxCls = 'box'
            if ($text -match '^(ok|warn)\s+(.*)$') {
                $boxCls = if ($Matches[1] -eq 'ok') { 'box green' } else { 'box warn' }
                $text = $Matches[2]
            }
            [void]$sb.AppendLine('    <div class="' + $boxCls + '"><p>' + (Esc $text) + '</p></div>')
            continue
        }

        if ($t.StartsWith('|')) {
            Close-List ([ref]$listOpen) $sb
            Close-Card ([ref]$cardOpen) $sb
            $cells = @($t.Trim('|') -split '\|' | ForEach-Object { $_.Trim() })
            $allSep = $true
            foreach ($c in $cells) { if ($c -notmatch '^:?-{2,}:?$') { $allSep = $false; break } }
            if ($allSep) { continue }
            [void]$table.Add($cells)
            continue
        }

        Close-List ([ref]$listOpen) $sb
        [void]$sb.AppendLine('    <p>' + (Esc $t) + '</p>')
    }

    Flush-Table $table $sb
    Close-List ([ref]$listOpen) $sb
    Close-Card ([ref]$cardOpen) $sb
    Close-Container ([ref]$container) $sb
    [void]$sb.AppendLine('  </section>')
    return $sb.ToString()
}

$raw = Read-Utf8 $Source
$raw = $raw.Replace("`r`n", "`n").Replace("`r", "`n")
$parts = [regex]::Split($raw, '(?m)^[ \t]*---[ \t]*$')

$deckTitle = 'Presentation'
$firstSlide = 1
$metaText = $parts[0]
if ($parts[0].Trim() -eq '' -and $parts.Count -gt 1) {
    $metaText = $parts[1]
    $firstSlide = 2
}
foreach ($ml in ($metaText -split "`n")) {
    if ($ml -match '^\s*title\s*:\s*(.+?)\s*$') { $deckTitle = $Matches[1] }
}

$slides = New-Object System.Collections.ArrayList
for ($k = $firstSlide; $k -lt $parts.Count; $k++) {
    $html = Render-Slide $parts[$k]
    if ($html -ne '') { [void]$slides.Add($html.TrimEnd()) }
}

if ($slides.Count -eq 0) { throw 'No slides found in deck.md' }

$style = Read-Utf8 $Style
$tpl = Read-Utf8 $Template
$out = $tpl.Replace('{{STYLE}}', $style)
$out = $out.Replace('{{TITLE}}', $deckTitle)
$out = $out.Replace('{{SLIDES}}', ($slides -join "`n`n"))

if (-not (Test-Path $OutDir)) { [void](New-Item -ItemType Directory -Path $OutDir) }
$target = Join-Path $OutDir $OutName
[System.IO.File]::WriteAllText($target, $out, $utf8)

Write-Host ('Slides: ' + $slides.Count)
Write-Host ('Output: ' + $target)
