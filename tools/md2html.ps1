param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Out
)

# Minimal Markdown -> standalone HTML for the user manual.
# Supports headings, paragraphs, bullet/numbered lists, tables, fenced code,
# bold, italic, inline code and links. ASCII-only on purpose: Windows
# PowerShell 5.1 reads .ps1 without BOM as ANSI.

$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Esc([string]$s) {
    if ($null -eq $s) { return '' }
    return $s.Replace('&', '&amp;').Replace('<', '&lt;').Replace('>', '&gt;')
}

function Inline([string]$s) {
    $s = Esc $s
    $codes = New-Object System.Collections.ArrayList
    $sb = New-Object System.Text.StringBuilder
    $i = 0
    while ($i -lt $s.Length) {
        $ch = $s[$i]
        if ($ch -eq '`') {
            $j = $s.IndexOf('`', $i + 1)
            if ($j -gt $i) {
                $code = $s.Substring($i + 1, $j - $i - 1)
                $n = $codes.Count
                [void]$codes.Add($code)
                [void]$sb.Append([char]0x1A)
                [void]$sb.Append($n.ToString())
                [void]$sb.Append([char]0x1B)
                $i = $j + 1
                continue
            }
        }
        [void]$sb.Append($ch)
        $i++
    }
    $s = $sb.ToString()
    $s = [regex]::Replace($s, '\*\*(.+?)\*\*', '<b>$1</b>')
    $s = [regex]::Replace($s, '\*(.+?)\*', '<i>$1</i>')
    $s = [regex]::Replace($s, '\[([^\]]+)\]\(([^)]+)\)', '<a href="$2">$1</a>')
    for ($k = 0; $k -lt $codes.Count; $k++) {
        $mark = ([string]([char]0x1A)) + $k.ToString() + ([string]([char]0x1B))
        $s = $s.Replace($mark, '<code>' + $codes[$k] + '</code>')
    }
    return $s
}

$lines = [System.IO.File]::ReadAllLines($Source, [System.Text.Encoding]::UTF8)

$title = 'GlobalModelConfigurator'
foreach ($ln in $lines) {
    if ($ln -match '^#\s+(.+)$') { $title = $Matches[1].Trim(); break }
}

$script:html = New-Object System.Text.StringBuilder
$script:para = New-Object System.Collections.ArrayList
$script:table = New-Object System.Collections.ArrayList
$script:code = New-Object System.Collections.ArrayList
$script:list = ''
$script:codeLang = ''
$inCode = $false

function Flush-Para {
    if ($script:para.Count -gt 0) {
        $text = ($script:para -join ' ')
        [void]$script:html.AppendLine('<p>' + (Inline $text) + '</p>')
        $script:para.Clear()
    }
}

function Close-List {
    if ($script:list -eq 'ul') { [void]$script:html.AppendLine('</ul>') }
    elseif ($script:list -eq 'ol') { [void]$script:html.AppendLine('</ol>') }
    $script:list = ''
}

function Flush-Table {
    if ($script:table.Count -eq 0) { return }
    [void]$script:html.AppendLine('<table>')
    $first = $true
    foreach ($row in $script:table) {
        if ($first) {
            [void]$script:html.AppendLine('<thead><tr>')
            foreach ($c in $row) { [void]$script:html.Append('<th>' + (Inline $c) + '</th>') }
            [void]$script:html.AppendLine('</tr></thead><tbody>')
            $first = $false
        }
        else {
            [void]$script:html.AppendLine('<tr>')
            foreach ($c in $row) { [void]$script:html.Append('<td>' + (Inline $c) + '</td>') }
            [void]$script:html.AppendLine('</tr>')
        }
    }
    [void]$script:html.AppendLine('</tbody></table>')
    $script:table.Clear()
}

[void]$script:html.AppendLine('<!DOCTYPE html>')
[void]$script:html.AppendLine('<html lang="ru"><head><meta charset="utf-8">')
[void]$script:html.AppendLine('<title>' + (Esc $title) + '</title>')
[void]$script:html.AppendLine('<style>')
[void]$script:html.AppendLine('@page{size:A4;margin:16mm 14mm}')
[void]$script:html.AppendLine('body{font-family:"Segoe UI",Arial,sans-serif;font-size:10.5pt;line-height:1.45;color:#1a1a1a;margin:0}')
[void]$script:html.AppendLine('h1{font-size:20pt;margin:0 0 8pt;color:#123a5e}')
[void]$script:html.AppendLine('h2{font-size:14pt;margin:16pt 0 6pt;color:#123a5e;border-bottom:1px solid #cfd8e3;padding-bottom:2pt;page-break-after:avoid}')
[void]$script:html.AppendLine('h3{font-size:11.5pt;margin:12pt 0 4pt;color:#1f4e79;page-break-after:avoid}')
[void]$script:html.AppendLine('p{margin:0 0 6pt}')
[void]$script:html.AppendLine('ul,ol{margin:0 0 7pt 18pt;padding:0}')
[void]$script:html.AppendLine('li{margin:0 0 2pt}')
[void]$script:html.AppendLine('code{font-family:Consolas,"Courier New",monospace;font-size:9pt;background:#f2f4f7;padding:1px 3px;border-radius:2px}')
[void]$script:html.AppendLine('pre{background:#f6f7f9;border:1px solid #dde2e8;border-radius:3px;padding:6pt 8pt;white-space:pre-wrap;page-break-inside:avoid}')
[void]$script:html.AppendLine('pre code{background:none;padding:0;font-size:9pt}')
[void]$script:html.AppendLine('table{border-collapse:collapse;width:100%;margin:0 0 8pt;font-size:9pt}')
[void]$script:html.AppendLine('th,td{border:1px solid #c9d1da;padding:3pt 5pt;vertical-align:top;text-align:left}')
[void]$script:html.AppendLine('th{background:#eef2f6;font-weight:600}')
[void]$script:html.AppendLine('tr{page-break-inside:avoid}')
[void]$script:html.AppendLine('</style></head><body>')

foreach ($line in $lines) {
    $t = $line.Trim()

    if ($inCode) {
        if ($t -match '^```') {
            $class = ''
            if ($script:codeLang -ne '') { $class = ' class="language-' + (Esc $script:codeLang) + '"' }
            [void]$script:html.AppendLine('<pre><code' + $class + '>' + (Esc ($script:code -join "`n")) + '</code></pre>')
            $script:code.Clear()
            $script:codeLang = ''
            $inCode = $false
        }
        else {
            [void]$script:code.Add($line)
        }
        continue
    }

    if ($t -match '^```(\w*)') {
        Flush-Para
        Close-List
        Flush-Table
        $inCode = $true
        $script:codeLang = $Matches[1]
        continue
    }

    if ($t -eq '') {
        Flush-Para
        Close-List
        Flush-Table
        continue
    }

    if ($t -match '^(#{1,6})\s+(.*)$') {
        Flush-Para
        Close-List
        Flush-Table
        $level = $Matches[1].Length
        [void]$script:html.AppendLine('<h' + $level + '>' + (Inline $Matches[2]) + '</h' + $level + '>')
        continue
    }

    if ($t.StartsWith('|')) {
        Flush-Para
        Close-List
        $cells = @($t.Trim('|') -split '\|' | ForEach-Object { $_.Trim() })
        $isSep = $true
        foreach ($c in $cells) {
            if ($c -notmatch '^:?-{2,}:?$') { $isSep = $false; break }
        }
        if (-not $isSep) { [void]$script:table.Add($cells) }
        continue
    }
    else {
        Flush-Table
    }

    if ($t -match '^[-*]\s+(.*)$') {
        Flush-Para
        if ($script:list -ne 'ul') {
            Close-List
            [void]$script:html.AppendLine('<ul>')
            $script:list = 'ul'
        }
        [void]$script:html.AppendLine('<li>' + (Inline $Matches[1]) + '</li>')
        continue
    }

    if ($t -match '^\d+\.\s+(.*)$') {
        Flush-Para
        if ($script:list -ne 'ol') {
            Close-List
            [void]$script:html.AppendLine('<ol>')
            $script:list = 'ol'
        }
        [void]$script:html.AppendLine('<li>' + (Inline $Matches[1]) + '</li>')
        continue
    }

    if ($t -match '^---+$') {
        Flush-Para
        Close-List
        Flush-Table
        [void]$script:html.AppendLine('<hr>')
        continue
    }

    Close-List
    [void]$script:para.Add($t)
}

Flush-Para
Close-List
Flush-Table

[void]$script:html.AppendLine('</body></html>')

$dir = Split-Path -Parent $Out
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
[System.IO.File]::WriteAllText($Out, $script:html.ToString(), $utf8)
