<#
.SYNOPSIS
Builds the game, runs its self-test and prints a short summary. See docs/SELFTEST.md.
.EXAMPLE
powershell -ExecutionPolicy Bypass -File tools\selftest.ps1
.EXAMPLE
powershell -ExecutionPolicy Bypass -File tools\selftest.ps1 -Only scenarios -NoBuild
#>
param(
    # Which parts to run. The build is always first unless -NoBuild is given.
    [ValidateSet('frames', 'pictures', 'scenarios', 'vehicles')]
    [string[]] $Only = @('frames', 'pictures', 'scenarios'),
    # Use the player built last time.
    [switch] $NoBuild,
    # Make this run's frame times and pictures the ones later runs are compared with.
    [switch] $Accept,
    # Show the game's window, and do not run it on a hidden desktop.
    [switch] $Visible,
    # Unity.exe, if it is not where Unity Hub puts it.
    [string] $Unity = $env:UNITY_EDITOR,
    # Where the copy of the project, the player, the results and the baseline are kept.
    [string] $Work = (Join-Path $env:LOCALAPPDATA 'UnityTTD-selftest'),
    [int] $BuildMinutes = 40,
    [int] $RunMinutes = 20
)
$ErrorActionPreference = 'Stop'
$source = Split-Path -Parent $PSScriptRoot
$copy = Join-Path $Work 'project'
$player = Join-Path $Work 'player\UnityTTD.exe'
$results = Join-Path $Work 'last'
$baseline = Join-Path $Work 'baseline'
$summary = Join-Path $results 'summary.txt'

Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class HiddenStart
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb;
        public string reserved, desktop, title;
        public int x, y, xSize, ySize, xChars, yChars, fill, flags;
        public short show, reserved2;
        public IntPtr reserved3, input, output, error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr process, thread;
        public int processId, threadId;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(string application, string command, IntPtr process, IntPtr thread, bool inherit,
        uint flags, IntPtr environment, string folder, ref StartupInfo startup, out ProcessInformation information);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    public static int Start(string command)
    {
        const uint everything = 0x10000000;
        if (CreateDesktop("UnityTTDSelfTest", IntPtr.Zero, IntPtr.Zero, 0, everything, IntPtr.Zero) == IntPtr.Zero) throw new Win32Exception();
        var startup = new StartupInfo { desktop = "UnityTTDSelfTest" };
        startup.cb = Marshal.SizeOf(startup);
        ProcessInformation started;
        if (!CreateProcess(null, command, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null, ref startup, out started)) throw new Win32Exception();
        CloseHandle(started.thread);
        CloseHandle(started.process);
        return started.processId;
    }
}
'@

# Waits for a program this script started, and stops it and what it started if it takes too long.
function Wait-Or-Stop($process, [int] $minutes) {
    $null = $process.Handle
    if ($process.WaitForExit($minutes * 60000)) { return $true }
    & taskkill.exe /T /F /PID $process.Id | Out-Null
    return $false
}

function Finish([string[]] $lines, [int] $code) {
    $lines | Set-Content -Path $summary -Encoding UTF8
    $lines | Write-Output
    # The speed test's result is short enough to paste into a message.
    if ($Only -contains 'vehicles') { try { Set-Clipboard -Value $lines; Write-Output 'The result is copied. Paste it where you want it.' } catch { } }
    Write-Output "Summary: $summary"
    exit $code
}

New-Item -ItemType Directory -Force -Path $Work | Out-Null
if (Test-Path $results) { Remove-Item -Recurse -Force $results }
New-Item -ItemType Directory -Force -Path $results | Out-Null

$commit = 'unknown commit'
try {
    $commit = (& git -C $source log -1 --format='%h %s')
    if (& git -C $source status --porcelain) { $commit += ' (with changes not committed)' }
} catch { }
$head = @("UnityTTD self-test of $commit")

if (-not $NoBuild) {
    if (-not $Unity) {
        $version = ((Get-Content (Join-Path $source 'ProjectSettings\ProjectVersion.txt') | Select-String '^m_EditorVersion: (.+)$').Matches[0].Groups[1].Value).Trim()
        $Unity = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$version\Editor\Unity.exe"
        $second = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json'
        if (-not (Test-Path $Unity) -and (Test-Path $second)) {
            $folder = Get-Content $second -Raw | ConvertFrom-Json
            if ($folder) { $Unity = Join-Path $folder "$version\Editor\Unity.exe" }
        }
    }
    if (-not (Test-Path $Unity)) { Finish ($head + "RESULT: FAIL", "Unity.exe was not found. Give it with -Unity.") 1 }

    # A copy of the project, so the open editor and the working copy are left alone. Its Library is kept for the next build.
    foreach ($folder in 'Assets', 'Packages', 'ProjectSettings') {
        & robocopy.exe (Join-Path $source $folder) (Join-Path $copy $folder) /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { Finish ($head + "RESULT: FAIL", "Could not copy $folder to $copy.") 1 }
    }
    if (Test-Path (Split-Path $player)) { Remove-Item -Recurse -Force (Split-Path $player) }
    $log = Join-Path $results 'build.log'
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $build = Start-Process -FilePath $Unity -PassThru -WindowStyle Hidden -ArgumentList "-batchmode -quit -projectPath `"$copy`" -buildTarget Win64 -executeMethod SelfTestBuild.Build -selftestoutput `"$player`" -logFile `"$log`""
    try { $build.PriorityClass = 'BelowNormal' } catch { }
    $finished = Wait-Or-Stop $build $BuildMinutes
    $took = '{0:0} s' -f $clock.Elapsed.TotalSeconds
    if (-not $finished -or $build.ExitCode -ne 0 -or -not (Test-Path $player)) {
        $errors = @()
        if (Test-Path $log) {
            $errors = @(Select-String -Path $log -Pattern 'error CS\d+', 'Shader error', '^Error building', 'BuildFailedException', 'Fatal Error', 'another Unity instance', 'No valid Unity Editor license' |
                ForEach-Object { $_.Line.Trim() } | Select-Object -Unique -First 20)
        }
        $why = if ($finished) { "Build: FAILED after $took" } else { "Build: HUNG, stopped after $BuildMinutes minutes" }
        Finish ($head + "RESULT: FAIL", $why + $errors + "Full log: $log") 1
    }
    $head += "Build: ok ($took)"
}
if (-not (Test-Path $player)) { Finish ($head + "RESULT: FAIL", "There is no built player yet. Run without -NoBuild.") 1 }

$playerLog = Join-Path $results 'player.log'
$command = "`"$player`" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile `"$playerLog`" -selftest `"$results`" -selftestbaseline `"$baseline`" -selftestparts $($Only -join ',')"
if ($Visible) {
    $game = Start-Process -FilePath $player -PassThru -ArgumentList $command.Substring($player.Length + 3)
} else {
    $game = Get-Process -Id ([HiddenStart]::Start($command))
}
$finished = Wait-Or-Stop $game $RunMinutes

$report = Join-Path $results 'report.txt'
if (-not (Test-Path $report)) {
    $why = if (Test-Path (Join-Path $results 'hung.txt')) { 'Run: HUNG. ' + (Get-Content (Join-Path $results 'hung.txt') -Raw) }
        elseif (-not $finished) { "Run: HUNG, stopped after $RunMinutes minutes" }
        else { 'Run: the game closed before it wrote a report' }
    Finish ($head + "RESULT: FAIL", $why, "Log: $playerLog") 1
}
$lines = @(Get-Content $report -Encoding UTF8)

# The first run of a part becomes what later runs are compared with; after that only -Accept does.
New-Item -ItemType Directory -Force -Path (Join-Path $baseline 'pictures') | Out-Null
$frames = Join-Path $results 'frames.txt'
if ((Test-Path $frames) -and ($Accept -or -not (Test-Path (Join-Path $baseline 'frames.txt')))) { Copy-Item $frames $baseline -Force }
$pictures = Join-Path $results 'pictures'
if (Test-Path $pictures) {
    foreach ($picture in Get-ChildItem $pictures -Filter *.png) {
        $kept = Join-Path $baseline "pictures\$($picture.Name)"
        if ($Accept -or -not (Test-Path $kept)) { Copy-Item $picture.FullName $kept -Force }
    }
}
if ($Accept) { $lines += 'Saved as the new baseline.' }
$changed = Join-Path $results 'changed'
if (Test-Path $changed) { $lines += "Changed pictures: $changed" }
Finish ($head + $lines) ([int]($lines[0] -ne 'RESULT: PASS'))
