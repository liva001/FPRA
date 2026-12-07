# Uji penerimaan otomatis (Agen Q, §7.6 butir 3).
#
# Menjalankan sesi AutoPilot di Unity batch mode, memvalidasi log dengan
# Tools/verify_logs.py dan pipeline analisis, lalu menulis ringkasan ke
# docs/acceptance-results.md (lampiran docs/qa-report.md).
#
# Contoh:
#   pwsh Tools/run_acceptance.ps1 -Profiles flee,hide -Seconds 760
#   pwsh Tools/run_acceptance.ps1 -Profiles flee -Order A -Determinism
#
# CATATAN PENTING:
#  - timescale dipercepat (-timescale > 1) BERMASALAH di batch mode Unity 2022.3
#    (fisika tidak mengintegrasikan kecepatan seperti seharusnya), jadi uji
#    penerimaan selalu memakai waktu nyata (timeScale = 1).
#  - Satu sesi penuh ± 10–12 menit. Jangan menyalakan dua instance Unity pada
#    proyek yang sama (lockfile Library).

param(
    [string[]]$Profiles = @('flee', 'hide', 'freeze', 'approach'),
    [string]$Order = 'A',
    [int]$Seconds = 760,
    [switch]$SkipTutorial,
    [switch]$Determinism,
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe'
)

$ErrorActionPreference = 'Stop'
$tools = $PSScriptRoot
$unityRoot = Split-Path $tools -Parent
$impl = (Resolve-Path (Join-Path $unityRoot '..\implementation')).Path
$pipeline = Join-Path $impl 'pipeline\run_all.py'
$verify = Join-Path $tools 'verify_logs.py'
$logs = "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\Logs"
$runLogDir = Join-Path $unityRoot '..\.tmp'
New-Item -ItemType Directory -Force -Path $runLogDir | Out-Null

$results = @()

function Invoke-Session {
    param([string]$Profile, [string]$Pid, [string]$OrderCondition, [int]$Limit, [string]$Tag)

    $log = Join-Path $runLogDir "accept-$Tag.log"
    $args = @(
        '-batchmode', '-nographics', '-projectPath', $unityRoot,
        '-logFile', $log,
        '-executeMethod', 'FfhfGame.EditorTools.AutoRun.Boot',
        '-pid', $Pid, '-order', $OrderCondition,
        '-autopilot', $Profile, '-session-seconds', "$Limit", '-quit-after-session'
    )
    if ($SkipTutorial) { $args += '-skip-tutorial' }

    Write-Host "== sesi $Pid ($Profile, order $OrderCondition) =="
    $proc = Start-Process -FilePath $Unity -ArgumentList $args -PassThru
    if (-not $proc.WaitForExit(($Limit + 420) * 1000)) {
        $proc.Kill()
        Write-Warning "sesi $Pid melewati batas waktu; dihentikan"
    }
    Write-Host "   unity exit: $($proc.ExitCode)"
    return $log
}

function Test-Session {
    param([string]$Pid, [string]$Profile, [string]$OrderCondition, [string]$Tag)

    $verifyOut = & python $verify $logs --session $Pid 2>&1 | Out-String
    $verifyOk = ($LASTEXITCODE -eq 0)

    # impor ke data/raw lalu jalankan check pipeline pada salinan
    $meta = Get-ChildItem -Path $logs -Filter "$Pid`_meta_*.json" | Sort-Object LastWriteTime | Select-Object -Last 1
    $pipelineOk = $false
    $pipelineOut = ''
    if ($meta) {
        # host PowerShell yang sedang berjalan (Windows PowerShell 5.1 atau pwsh 7)
        $hostExe = (Get-Process -Id $PID).Path
        & $hostExe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'import_session.ps1') -SessionId $Pid -Source $logs | Out-Null
        Push-Location $impl
        try {
            $pipelineOut = & python $pipeline check --session $Pid 2>&1 | Out-String
            $pipelineOk = ($LASTEXITCODE -eq 0)
        }
        finally { Pop-Location }
    }

    $script:results += [pscustomobject]@{
        sid = $Pid
        profile = $Profile
        order = $OrderCondition
        tag = $Tag
        verify_ok = $verifyOk
        verify = $verifyOut.Trim()
        pipeline_ok = $pipelineOk
        pipeline = $pipelineOut.Trim()
    }
    Write-Host "   verify_logs: $verifyOk ; pipeline: $pipelineOk"
}

$index = 0
foreach ($profile in $Profiles) {
    $index++
    $pid_ = 'P{0:D3}' -f (200 + $index)
    $tag = "$profile-$Order-$pid_"
    Invoke-Session -Profile $profile -Pid $pid_ -OrderCondition $Order -Limit $Seconds -Tag $tag | Out-Null
    Test-Session -Pid $pid_ -Profile $profile -OrderCondition $Order -Tag $tag
}

if ($Determinism) {
    Write-Host "== uji determinisme: profil hide dua kali =="
    $onsets = @()
    foreach ($round in 1, 2) {
        $pid_ = 'P{0:D3}' -f (230 + $round)
        $tag = "det-$round-$pid_"
        Invoke-Session -Profile 'hide' -Pid $pid_ -OrderCondition $Order -Limit $Seconds -Tag $tag | Out-Null
        Test-Session -Pid $pid_ -Profile 'hide' -OrderCondition $Order -Tag $tag
        $ev = Get-ChildItem -Path $logs -Filter "$pid_`_events_*.jsonl" | Sort-Object LastWriteTime | Select-Object -Last 1
        if ($ev) {
            $onset = Get-Content $ev.FullName | ForEach-Object { $_ | ConvertFrom-Json } |
                     Where-Object { $_.e -eq 'ONSET' -and $_.eid -eq 'E4' } | Select-Object -First 1
            if ($onset) { $onsets += [int]$onset.t_ms }
        }
    }
    if ($onsets.Count -eq 2) {
        $delta = [math]::Abs($onsets[0] - $onsets[1])
        Write-Host "   onset E4: $($onsets[0]) vs $($onsets[1]) ms -> selisih $delta ms (batas 200 ms)"
        $script:results += [pscustomobject]@{
            sid = 'determinism'; profile = 'hide'; order = $Order; tag = 'onset-e4'
            verify_ok = ($delta -lt 200); verify = "onset E4 delta = $delta ms"
            pipeline_ok = $true; pipeline = ''
        }
    } else {
        Write-Warning "tidak cukup data onset E4 untuk uji determinisme"
    }
}

$reportPath = Join-Path $unityRoot 'docs\acceptance-results.md'
$lines = @(
    '# Hasil uji penerimaan otomatis', '',
    "Dijalankan: $(Get-Date -Format 'yyyy-MM-dd HH:mm')  •  order $Order  •  batas sesi $Seconds s  •  timeScale 1", '',
    '| sid | profil | verify_logs | pipeline check |', '| --- | --- | --- | --- |'
)
foreach ($r in $results) {
    $lines += "| $($r.sid) | $($r.profile) | $(if ($r.verify_ok) {'lulus'} else {'GAGAL'}) | $(if ($r.pipeline_ok) {'lulus'} else {'GAGAL'}) |"
}
$lines += '', '## Rincian', ''
foreach ($r in $results) {
    $lines += "### $($r.sid) — $($r.profile) ($($r.tag))", '', '```', $r.verify, '```', ''
    if ($r.pipeline) { $lines += '```', $r.pipeline, '```', '' }
}
$lines | Set-Content -Encoding utf8 $reportPath
Write-Host "laporan ditulis: $reportPath"

$failed = @($results | Where-Object { -not $_.verify_ok -or -not $_.pipeline_ok })
Write-Host "sesi gagal: $($failed.Count)/$($results.Count)"
exit ($(if ($failed.Count -gt 0) { 1 } else { 0 }))
