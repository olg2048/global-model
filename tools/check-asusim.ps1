param(
    [Parameter(Mandatory = $true)][string]$InputFile,
    [string]$SimulatorDir = 'D:\D\АСУСИМ',
    [string]$BackupDir = '',
    [int]$TimeoutSeconds = 60
)

# Checks generated C# in ASUSIM (SimEditorClient):
#   1. starts SimEditorClient from SimulatorDir;
#   2. opens "Редактирование моделей мат.моделей";
#   3. creates a new "Функция" model;
#   4. pastes InputFile into the code editor;
#   5. clicks "Проверить" and expects "Информация / Успешно";
#   6. closes SimEditor without saving; verifies sim.db is unchanged.
# Exit code 0 = success, 1 = error.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms

Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class AsusimCheckWin {
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lp);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr hWnd, bool altTab);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int n);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);

    public static IntPtr FindDialog(uint pid) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p != pid || !IsWindowVisible(h)) return true;
            var c = new StringBuilder(128); GetClassName(h, c, 128);
            if (c.ToString() == "#32770") { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
"@

function Fail-Check([string]$message) {
    Write-Host ("ASUSIM CHECK FAILED: " + $message)
    exit 1
}

function Get-ProcessMainWindow($proc) {
    for ($i = 0; $i -lt 60; $i++) {
        $proc.Refresh()
        if ($proc.HasExited) { return [IntPtr]::Zero }
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { return $proc.MainWindowHandle }
        Start-Sleep -Milliseconds 250
    }
    return [IntPtr]::Zero
}

function Click-At([IntPtr]$hWnd, [int]$x, [int]$y) {
    $fg = [AsusimCheckWin]::GetForegroundWindow()
    $fgPid = [uint32]0
    $fgThread = [AsusimCheckWin]::GetWindowThreadProcessId($fg, [ref]$fgPid)
    $curThread = [AsusimCheckWin]::GetCurrentThreadId()
    if ($fgThread -ne 0 -and $fgThread -ne $curThread) { [AsusimCheckWin]::AttachThreadInput($curThread, $fgThread, $true) | Out-Null }
    if ([AsusimCheckWin]::IsIconic($hWnd)) { [AsusimCheckWin]::ShowWindow($hWnd, 9) | Out-Null; Start-Sleep -Milliseconds 400 }
    [AsusimCheckWin]::SetWindowPos($hWnd, [IntPtr](-1), 0, 0, 0, 0, 0x0001 -bor 0x0002 -bor 0x0040) | Out-Null
    [AsusimCheckWin]::BringWindowToTop($hWnd) | Out-Null
    [AsusimCheckWin]::SwitchToThisWindow($hWnd, $true)
    [AsusimCheckWin]::SetForegroundWindow($hWnd) | Out-Null
    if ($fgThread -ne 0 -and $fgThread -ne $curThread) { [AsusimCheckWin]::AttachThreadInput($curThread, $fgThread, $false) | Out-Null }
    Start-Sleep -Milliseconds 350
    [AsusimCheckWin]::SetCursorPos($x, $y) | Out-Null
    Start-Sleep -Milliseconds 100
    [AsusimCheckWin]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    [AsusimCheckWin]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 150
}

function Send-Ctrl([byte]$vk) {
    [AsusimCheckWin]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero)
    [AsusimCheckWin]::keybd_event($vk, 0, 0, [UIntPtr]::Zero)
    [AsusimCheckWin]::keybd_event($vk, 0, 2, [UIntPtr]::Zero)
    [AsusimCheckWin]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
}

function Get-ByType($root, $controlType) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType)
    return $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Find-ByAid($root, [string]$aid) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $aid)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Find-ByName($root, [string]$name) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Invoke-Element($el) {
    $p = $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $p.Invoke()
}

function Get-DialogText([IntPtr]$hDlg) {
    $el = [System.Windows.Automation.AutomationElement]::FromHandle($hDlg)
    if ($null -eq $el) { return '' }
    $all = $el.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $parts = New-Object System.Collections.ArrayList
    [void]$parts.Add($el.Current.Name)
    foreach ($e in $all) { if ($e.Current.Name) { [void]$parts.Add($e.Current.Name) } }
    return ($parts -join ' | ')
}

if (-not (Test-Path -LiteralPath $InputFile)) { Fail-Check ("input file not found: " + $InputFile) }
$exe = Join-Path $SimulatorDir 'SimEditorClient.exe'
if (-not (Test-Path -LiteralPath $exe)) { Fail-Check ("SimEditorClient.exe not found: " + $exe) }
if (Get-Process SimEditorClient -ErrorAction SilentlyContinue) { Fail-Check "SimEditorClient.exe is already running. Close it and retry." }
if ([string]::IsNullOrEmpty($BackupDir)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $BackupDir = Join-Path $repoRoot 'generator\data\backups'
    if (-not (Test-Path -LiteralPath $BackupDir)) { New-Item -ItemType Directory -Path $BackupDir -Force | Out-Null }
}
$db = Join-Path $SimulatorDir 'sim.db'
$dbBackup = Join-Path $BackupDir ('sim-before-check-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.db')
if (Test-Path -LiteralPath $db) {
    Copy-Item -LiteralPath $db -Destination $dbBackup -Force
    $dbHashBefore = (Get-FileHash -LiteralPath $db -Algorithm MD5).Hash
}

$code = [System.IO.File]::ReadAllText($InputFile, [System.Text.Encoding]::GetEncoding(1251))
[System.Windows.Forms.Clipboard]::SetText($code)

$proc = Start-Process -FilePath $exe -WorkingDirectory $SimulatorDir -PassThru
try {
    $mainHwnd = Get-ProcessMainWindow $proc
    if ($mainHwnd -eq [IntPtr]::Zero) { Fail-Check "SimEditor window did not appear." }
    Start-Sleep -Milliseconds 2000
    $main = [System.Windows.Automation.AutomationElement]::FromHandle($mainHwnd)

    # Open the math model editor (if not already there).
    $needEditor = $true
    for ($i = 0; $i -lt 20; $i++) {
        $proc.Refresh()
        if ($proc.MainWindowTitle -eq 'Редактор математических моделей') { $needEditor = $false; break }
        if ($proc.HasExited) { Fail-Check "SimEditor exited before opening the model editor." }
        Start-Sleep -Milliseconds 250
    }
    if ($needEditor) {
        $buttons = Get-ByType $main ([System.Windows.Automation.ControlType]::Button)
        $target = $null
        foreach ($b in $buttons) { if ($b.Current.HelpText -eq 'Редактирование моделей мат.моделей') { $target = $b; break } }
        if ($null -eq $target) { Fail-Check "model editor button not found." }
        Invoke-Element $target
        $ok = $false
        for ($i = 0; $i -lt 40; $i++) {
            Start-Sleep -Milliseconds 250
            $proc.Refresh()
            if ($proc.MainWindowTitle -eq 'Редактор математических моделей') { $ok = $true; break }
        }
        if (-not $ok) { Fail-Check "model editor did not open." }
    }
    Start-Sleep -Milliseconds 800
    $main = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)

    # Create a new model (second 24x24 button above the model list).
    $list = Find-ByAid $main 'ItemsListBox'
    if ($null -eq $list) { Fail-Check "model list not found." }
    $lr = $list.Current.BoundingRectangle
    $buttons = Get-ByType $main ([System.Windows.Automation.ControlType]::Button)
    $listButtons = New-Object System.Collections.ArrayList
    foreach ($b in $buttons) {
        $r = $b.Current.BoundingRectangle
        if ($r.Width -ge 16 -and $r.Width -le 48 -and $r.Height -ge 16 -and $r.Height -le 48 -and $r.X -ge $lr.X -and $r.X -le $lr.Right -and $r.Y -ge ($lr.Y - 140) -and $r.Y -le $lr.Y) {
            [void]$listButtons.Add($b)
        }
    }
    if ($listButtons.Count -lt 2) { Fail-Check "add-model button not found." }
    $sorted = $listButtons | Sort-Object { $_.Current.BoundingRectangle.X }
    Invoke-Element $sorted[1]
    Start-Sleep -Milliseconds 600

    # Select model type "Функция" (first item) and confirm.
    $typeCombo = Find-ByAid $main 'InstanceTypeComboBox'
    if ($null -eq $typeCombo) { Fail-Check "model type dialog not found." }
    $ep = $typeCombo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $ep.Expand()
    Start-Sleep -Milliseconds 300
    $items = $typeCombo.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
    if ($items.Count -lt 1) { Fail-Check "model type list is empty." }
    $si = $items.Item(0).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    $si.Select()
    $ep.Collapse()
    Start-Sleep -Milliseconds 300
    $selectButton = Find-ByAid $main 'SelectButton'
    if ($null -eq $selectButton) { Fail-Check "select model type button not found." }
    for ($i = 0; $i -lt 20 -and -not $selectButton.Current.IsEnabled; $i++) { Start-Sleep -Milliseconds 150 }
    if (-not $selectButton.Current.IsEnabled) { Fail-Check "select model type button is disabled." }
    Invoke-Element $selectButton
    Start-Sleep -Milliseconds 1500

    # Wait for the code editor and paste the generated code.
    $hostEl = $null
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep -Milliseconds 250
        $main = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
        $hostEl = Find-ByAid $main 'CodeWindowsFormsHost'
        if ($null -ne $hostEl) { break }
    }
    if ($null -eq $hostEl) { Fail-Check "code editor not found." }
    $checkButton = $null
    for ($attempt = 0; $attempt -lt 8; $attempt++) {
        $main = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
        $hostEl = Find-ByAid $main 'CodeWindowsFormsHost'
        if ($null -eq $hostEl) { Start-Sleep -Milliseconds 300; continue }
        $hr = $hostEl.Current.BoundingRectangle
        [System.Windows.Forms.Clipboard]::SetText($code)
        Start-Sleep -Milliseconds 150
        Click-At $proc.MainWindowHandle ([int]($hr.X + $hr.Width / 2)) ([int]($hr.Y + $hr.Height / 2))
        Send-Ctrl 0x41
        Start-Sleep -Milliseconds 250
        Send-Ctrl 0x56
        Start-Sleep -Milliseconds 3000
        $main = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
        $checkButton = Find-ByName $main 'Проверить'
        if ($null -ne $checkButton -and $checkButton.Current.IsEnabled) { break }
    }
    if ($null -eq $checkButton) { Fail-Check "check button not found." }
    for ($i = 0; $i -lt 20 -and -not $checkButton.Current.IsEnabled; $i++) { Start-Sleep -Milliseconds 150 }
    if (-not $checkButton.Current.IsEnabled) { Fail-Check "check button is disabled (code was not pasted?)." }

    Invoke-Element $checkButton

    # Wait for the result dialog.
    $dlg = [IntPtr]::Zero
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $dlg = [AsusimCheckWin]::FindDialog([uint32]$proc.Id)
        if ($dlg -ne [IntPtr]::Zero) { break }
        if ($proc.HasExited) { Fail-Check "SimEditor exited during check." }
        Start-Sleep -Milliseconds 250
    }
    if ($dlg -eq [IntPtr]::Zero) { Fail-Check "check result dialog did not appear." }
    Start-Sleep -Milliseconds 300
    $dialogText = Get-DialogText $dlg
    Write-Host ("ASUSIM: " + $dialogText)

    # Dismiss the dialog (Enter = default OK), then close SimEditor without saving.
    [AsusimCheckWin]::SetForegroundWindow($dlg) | Out-Null
    Start-Sleep -Milliseconds 200
    [AsusimCheckWin]::keybd_event(0x0D, 0, 0, [UIntPtr]::Zero)
    [AsusimCheckWin]::keybd_event(0x0D, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 500

    $success = ($dialogText -match 'Успешно')
    if (-not $success) { Fail-Check ("ASUSIM reported: " + $dialogText) }
} finally {
    try {
        $proc.Refresh()
        if (-not $proc.HasExited) {
            [AsusimCheckWin]::PostMessage($proc.MainWindowHandle, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
            for ($i = 0; $i -lt 20; $i++) {
                Start-Sleep -Milliseconds 150
                $proc.Refresh()
                if ($proc.HasExited) { break }
            }
            if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
        }
    } catch { }
}

if ((Test-Path -LiteralPath $db) -and (Test-Path -LiteralPath $dbBackup)) {
    $dbHashAfter = (Get-FileHash -LiteralPath $db -Algorithm MD5).Hash
    if ($dbHashAfter -ne $dbHashBefore) {
        Copy-Item -LiteralPath $dbBackup -Destination $db -Force
        Write-Host "ASUSIM: sim.db changed during check; restored from backup."
    } else {
        Write-Host "ASUSIM: sim.db unchanged."
    }
}
Write-Host "ASUSIM CHECK OK: Успешно"
exit 0
