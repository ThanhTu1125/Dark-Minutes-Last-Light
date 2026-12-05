param(
    [ValidateSet("EditMode", "PlayMode", "All")]
    [string]$Platform = "All",

    [string]$UnityPath = "",

    [string]$TestFilter = ""
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$LockFile = Join-Path $ProjectRoot "Temp\UnityLockfile"
$LogsDir = Join-Path $ProjectRoot "Logs"

# 1. Kiểm tra Unity Editor có đang mở Project hay không
if (Test-Path $LockFile) {
    Write-Host "[ERROR] Phat hien Temp\UnityLockfile -> Unity Editor dang mo du an nay." -ForegroundColor Red
    Write-Host "Vui long dong Unity Editor truoc khi chay test CLI (-batchmode) de tranh xung dot file." -ForegroundColor Yellow
    exit 2
}

$runningUnity = Get-Process -Name "Unity" -ErrorAction SilentlyContinue
if ($runningUnity) {
    foreach ($proc in $runningUnity) {
        try {
            $cmd = (Get-CimInstance Win32_Process -Filter "ProcessId = $($proc.Id)" -ErrorAction SilentlyContinue).CommandLine
            if ($cmd -and $cmd -like "*$ProjectRoot*") {
                Write-Host "[ERROR] Unity Editor (PID $($proc.Id)) dang mo du an '$ProjectRoot'." -ForegroundColor Red
                Write-Host "Vui long dong Unity Editor truoc khi chay script nay." -ForegroundColor Yellow
                exit 2
            }
        }
        catch {
        }
    }
}

# 2. Tự tìm Unity.exe theo ProjectSettings/ProjectVersion.txt nếu chưa truyền -UnityPath
if ([string]::IsNullOrWhiteSpace($UnityPath)) {
    $versionFile = Join-Path $ProjectRoot "ProjectSettings\ProjectVersion.txt"
    $editorVersion = ""
    if (Test-Path $versionFile) {
        $match = Select-String -Path $versionFile -Pattern "^m_EditorVersion:\s*(.+)$" | Select-Object -First 1
        if ($match) {
            $editorVersion = $match.Matches[0].Groups[1].Value.Trim()
        }
    }

    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace($editorVersion)) {
        $candidates += "C:\Program Files\Unity\Hub\Editor\$editorVersion\Editor\Unity.exe"
        $candidates += "D:\Program Files\Unity\Hub\Editor\$editorVersion\Editor\Unity.exe"
    }
    $candidates += "C:\Program Files\Unity\Editor\Unity.exe"

    foreach ($cand in $candidates) {
        if (Test-Path $cand) {
            $UnityPath = $cand
            break
        }
    }
}

if ([string]::IsNullOrWhiteSpace($UnityPath) -or -not (Test-Path $UnityPath)) {
    Write-Host "[ERROR] Khong tim thay Unity.exe. Hay truyen tham so -UnityPath ""C:\...\Unity.exe""." -ForegroundColor Red
    exit 2
}

if (-not (Test-Path $LogsDir)) {
    New-Item -ItemType Directory -Path $LogsDir | Out-Null
}

function Invoke-UnityTestPlatform {
    param(
        [Parameter(Mandatory = $true)]
        [ValidateSet("EditMode", "PlayMode")]
        [string]$TargetPlatform
    )

    $resultsPath = Join-Path $LogsDir "TestResults-$TargetPlatform.xml"
    $logPath = Join-Path $LogsDir "UnityTest-$TargetPlatform.log"

    if (Test-Path $resultsPath) {
        Remove-Item $resultsPath -Force
    }

    # LUU Y: Khong truyen -quit khi chay -runTests; khong truyen -nographics cho PlayMode (URP 2D/UI).
    $argList = @(
        "-batchmode",
        "-projectPath", "`"$ProjectRoot`"",
        "-runTests",
        "-testPlatform", $TargetPlatform,
        "-testResults", "`"$resultsPath`"",
        "-logFile", "`"$logPath`""
    )

    if ($TargetPlatform -eq "EditMode") {
        $argList = @("-nographics") + $argList
    }

    if (-not [string]::IsNullOrWhiteSpace($TestFilter)) {
        $argList += @("-testFilter", "`"$TestFilter`"")
    }

    Write-Host ""
    Write-Host ">>> Dang chay Unity $TargetPlatform Tests..." -ForegroundColor Cyan
    Write-Host "    Unity: $UnityPath"
    Write-Host "    Log:   $logPath"

    $proc = Start-Process -FilePath $UnityPath -ArgumentList $argList -Wait -PassThru -NoNewWindow

    if (-not (Test-Path $resultsPath)) {
        Write-Host "[FAIL] Khong thay file ket qua '$resultsPath' (ExitCode=$($proc.ExitCode))." -ForegroundColor Red
        Write-Host "Kiem tra log chi tiet tai: $logPath" -ForegroundColor Yellow
        return $false
    }

    [xml]$xml = Get-Content $resultsPath -Raw
    $runNode = $xml.'test-run'
    $total = [int]$runNode.total
    $passed = [int]$runNode.passed
    $failed = [int]$runNode.failed
    $skipped = [int]$runNode.skipped
    $duration = $runNode.duration
    $resultState = $runNode.result

    $summaryColor = if ($failed -eq 0 -and $proc.ExitCode -eq 0) { "Green" } else { "Red" }
    Write-Host ("=== {0} SUMMARY: Result={1} | Total={2} | Passed={3} | Failed={4} | Skipped={5} | Duration={6}s ===" -f `
        $TargetPlatform.ToUpperInvariant(), $resultState, $total, $passed, $failed, $skipped, $duration) -ForegroundColor $summaryColor

    if ($failed -gt 0) {
        $failedCases = $xml.SelectNodes("//test-case[@result='Failed']")
        foreach ($tc in $failedCases) {
            Write-Host "  [FAIL] $($tc.fullname)" -ForegroundColor Red
            $msgNode = $tc.failure.message
            if ($msgNode) {
                $msgText = ($msgNode.InnerText -replace "`r`n", " ").Trim()
                Write-Host "         Message: $msgText" -ForegroundColor DarkYellow
            }
        }
    }

    return ($failed -eq 0 -and $proc.ExitCode -eq 0)
}

$platformsToRun = switch ($Platform) {
    "EditMode" { @("EditMode") }
    "PlayMode" { @("PlayMode") }
    default    { @("EditMode", "PlayMode") }
}

$allOk = $true
foreach ($p in $platformsToRun) {
    $ok = Invoke-UnityTestPlatform -TargetPlatform $p
    if (-not $ok) {
        $allOk = $false
    }
}

Write-Host ""
if ($allOk) {
    Write-Host "[ALL TESTS PASSED]" -ForegroundColor Green
    exit 0
}
else {
    Write-Host "[TESTS FAILED] Xem chi tiet trong thu muc Logs\." -ForegroundColor Red
    exit 1
}
