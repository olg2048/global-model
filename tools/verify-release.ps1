param(
    [Parameter(Mandatory = $true)][string]$Zip
)

# Проверка готового архива релиза/комплекта на примере example_Stender.
# Вызывается из build-release.ps1 и build-kit.ps1 перед сохранением выпуска.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Fail([string]$message) {
    Write-Host ("VERIFY FAILED: " + $message)
    exit 1
}

if (-not (Test-Path -LiteralPath $Zip)) { Fail ("archive not found: " + $Zip) }
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("verify-release-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path -LiteralPath $Zip).Path, $tmp)

    $required = @(
        "GlobalModelConfigurator.exe",
        "GeneratorLib.dll",
        "ConfiguratorLib.dll",
        "README.txt",
        "version.txt",
        "generator\data\ports.json",
        "generator\data\GNRC.xlsx",
        "examples\example_Stender\example_Stender.xlsx",
        "examples\example_Stender\example_Stender.tests.tsv",
        "kts-runner\KtsRunner.exe",
        "kts-runner\example_Stender.KTs.tsv",
        "kts-runner\example_Stender.devices.tsv",
        "kts-runner\README.txt",
        "docs\Руководство_пользователя.pdf",
        "docs\Руководство_по_шаблонам.pdf",
        "docs\Наладка_через_GMC_Live_и_АСУСИМ.pdf"
    )
    foreach ($rel in $required) {
        if (-not (Test-Path -LiteralPath (Join-Path $tmp $rel))) { Fail ("missing " + $rel) }
    $mdDocs = @(Get-ChildItem -LiteralPath (Join-Path $tmp "docs") -Filter "*.md" -File -ErrorAction SilentlyContinue)
    if ($mdDocs.Count -ne 0) { Fail ("internal markdown docs present in archive: " + ($mdDocs.Name -join ", ")) }
    }

    $tpl = Join-Path $tmp "templates"
    $templates = @(Get-ChildItem -LiteralPath $tpl -Filter "*.txt" -File)
    if ($templates.Count -ne 39) { Fail ("templates count " + $templates.Count + ", expected 39") }
    foreach ($bad in @("AI.txt", "PUMP.txt", "VALVE.txt")) {
        if (Test-Path -LiteralPath (Join-Path $tpl $bad)) { Fail ("obsolete template present: " + $bad) }
    }

    $verText = [System.IO.File]::ReadAllText((Join-Path $tmp "version.txt"), [System.Text.Encoding]::UTF8).Trim()
    if ($verText -notmatch "^\d+$") { Fail ("invalid version.txt: " + $verText) }
    if ([System.IO.Path]::GetFileName($Zip) -match "-v(\d+)-" -and ([int]$matches[1] -ne [int]$verText)) { Fail ("version.txt " + $verText + " does not match archive version") }

    $readme = [System.IO.File]::ReadAllText((Join-Path $tmp "README.txt"), [System.Text.Encoding]::UTF8)
    if ($readme -notmatch "НАЗНАЧЕНИЕ") { Fail "README.txt has no НАЗНАЧЕНИЕ section" }
    if ($readme -notmatch "KTsRunner") { Fail "README.txt has no KTsRunner mention" }
    if ($readme -notmatch "шаблоны и экземпляры") { Fail "README.txt has no ASUSIM devices (templates and instances) requirement" }

    $ktRows = @(Get-Content -LiteralPath (Join-Path $tmp "examples\example_Stender\example_Stender.tests.tsv") -Encoding UTF8 | Where-Object { $_ -match "^КТ\d" })
    if ($ktRows.Count -ne 4) { Fail ("example_Stender.tests.tsv KTs count " + $ktRows.Count + ", expected 4") }
    $ktsRows = @(Get-Content -LiteralPath (Join-Path $tmp "kts-runner\example_Stender.KTs.tsv") -Encoding UTF8 | Where-Object { $_ -match "^[1-9][0-9]*\t" })
    if ($ktsRows.Count -ne 4) { Fail ("example_Stender.KTs.tsv active KTs count " + $ktsRows.Count + ", expected 4") }

    # N2_Press is a separate ASUSIM AI device; the example must use its PV signal, not a constant.
    $exampleReadme = [System.IO.File]::ReadAllText((Join-Path $tmp "examples\example_Stender\README.txt"), [System.Text.Encoding]::UTF8)
    if ($exampleReadme -notmatch "N2_Press") { Fail "example_Stender README has no N2_Press device" }
    $ktsText = [System.IO.File]::ReadAllText((Join-Path $tmp "kts-runner\example_Stender.KTs.tsv"), [System.Text.Encoding]::UTF8)
    if ($ktsText -notmatch "N2_Press_PV=5") { Fail "example KTs has no N2_Press_PV=5 command" }

    # Генерация C# из книги архива и сверка с эталоном.
    $gen = Join-Path $root "generator\runner\model-gen.exe"
    if (-not (Test-Path -LiteralPath $gen)) { Fail "generator\runner\model-gen.exe not found in repository" }
    $outCs = Join-Path $tmp "_verify_model.txt"
    $genLog = & $gen --gnrc (Join-Path $tmp "examples\example_Stender\example_Stender.xlsx") --templates $tpl --out $outCs 2>&1
    if ($LASTEXITCODE -ne 0) { Fail ("C# generation failed: " + ($genLog -join " ")) }
    $golden = Join-Path $root "generator\tests\golden.txt"
    $a = [System.IO.File]::ReadAllBytes($outCs)
    $b = [System.IO.File]::ReadAllBytes($golden)
    if ($a.Length -ne $b.Length) { Fail ("generated C# length " + $a.Length + " != golden " + $b.Length) }
    for ($i = 0; $i -lt $a.Length; $i++) {
        if ($a[$i] -ne $b[$i]) { Fail ("generated C# differs from golden.txt at byte " + $i) }
    }
    $ascii = [System.Text.Encoding]::ASCII.GetString($a)
    if ($ascii.IndexOf('__in["N2_Press_PV"]') -lt 0) { Fail "generated C# does not read N2_Press_PV" }

    # Headless-проверка KTsRunner на примере из архива.
    $ktsExe = Join-Path $tmp "kts-runner\KtsRunner.exe"
    $ktsFile = Join-Path $tmp "kts-runner\example_Stender.KTs.tsv"
    $verifyLog = Join-Path $tmp "_verify_runner.txt"
    $proc = Start-Process -FilePath $ktsExe -ArgumentList @("--verify", "--model", ('"' + $outCs + '"'), "--kts", ('"' + $ktsFile + '"'), "--out", ('"' + $verifyLog + '"')) -Wait -PassThru
    if ($proc.ExitCode -ne 0) {
        $text = ""
        if (Test-Path -LiteralPath $verifyLog) { $text = [System.IO.File]::ReadAllText($verifyLog, [System.Text.Encoding]::UTF8) }
        Fail ("KTsRunner verify failed, exit " + $proc.ExitCode + ": " + $text)
    }
    $runnerText = [System.IO.File]::ReadAllText($verifyLog, [System.Text.Encoding]::UTF8)
    if (($runnerText -notmatch "УСПЕШНО") -or ($runnerText -notmatch "4 из 4")) {
        Fail ("KTsRunner verify result is not УСПЕШНО 4 из 4: " + $runnerText)
    }

    Write-Host ("VERIFY OK: " + [System.IO.Path]::GetFileName($Zip) + " (39 templates, N2_Press, 4 KTs, golden 65 lines, KTsRunner 4/4)")
} finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
exit 0
