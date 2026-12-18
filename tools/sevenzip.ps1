# Locates a 7-Zip console executable for encrypted USER-KIT archives.
# Search order: explicit path, GM_7Z, bundled tools\7zr.exe, PATH, Program Files.
function Find-SevenZip {
    param(
        [string]$Root = "",
        [string]$Explicit = ""
    )
    if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
    $candidates = @()
    if ($Explicit) { $candidates += $Explicit }
    if ($env:GM_7Z) { $candidates += $env:GM_7Z }
    $candidates += @(
        (Join-Path $Root "tools\7zr.exe"),
        (Join-Path $Root "tools\7z\7zr.exe"),
        (Join-Path $Root "tools\7z\7z.exe")
    )
    foreach ($name in @("7z.exe", "7zr.exe", "7za.exe")) {
        $cmd = Get-Command $name -ErrorAction SilentlyContinue
        if ($cmd -and $cmd.Source) { $candidates += $cmd.Source }
    }
    $candidates += @(
        "C:\Program Files\7-Zip\7z.exe",
        "C:\Program Files (x86)\7-Zip\7z.exe"
    )
    foreach ($path in $candidates) {
        if ($path -and (Test-Path -LiteralPath $path -PathType Leaf)) {
            return (Resolve-Path -LiteralPath $path).Path
        }
    }
    return $null
}
