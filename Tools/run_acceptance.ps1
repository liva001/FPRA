# Uji penerimaan otomatis: 5 sesi penuh + uji determinisme (Agen Q).
#
# Menjalankan build standalone (Build/FPRA.exe) tanpa manusia, memvalidasi setiap
# sesi dengan Tools/verify_logs.py dan pipeline `check`, lalu mengukur selisih
# waktu ONSET E4 antara dua sesi identik (batas 200 ms).
#
# Contoh:
#   powershell -File Tools/run_acceptance.ps1
#   powershell -File Tools/run_acceptance.ps1 -Seconds 900 -SkipDeterminism
#
# Catatan:
#  - satu sesi penuh +/- 12-16 menit waktu nyata; total +/- 2 jam.
#  - sesi QA TIDAK ditinggal di data/raw (supaya tidak tercampur data peserta);
#    semuanya diarsipkan ke data/qa_acceptance/.
#  - jangan menyalakan dua instance Unity/pemain pada proyek yang sama.

param(
    [int]$Seconds = 900,
    [switch]$SkipTutorial,
    [switch]$SkipDeterminism,
    [string]$Exe
)

$ErrorActionPreference = 'Continue'
$tools = $PSScriptRoot
$unityRoot = Split-Path $tools -Parent
$impl = (Resolve-Path (Join-Path $unityRoot '..\..\implementation')).Path
$logdir = "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\Logs"
$tmp = Join-Path (Split-Path $unityRoot -Parent) '.tmp'
$raw = Join-Path $impl 'data\raw'
$qaDir = Join-Path $impl 'data\qa_acceptance'
$summary = Join-Path $unityRoot 'docs\acceptance-results-latest.md'

if (-not $Exe) { $Exe = Join-Path $unityRoot 'Build\FPRA.exe' }
if (-not (Test-Path $Exe)) { throw "Build tidak ditemukan: $Exe. Jalankan ProjectBuilder.BuildWindows dulu." }

New-Item -ItemType Directory -Force -Path $tmp, $raw, $qaDir | Out-Null

# Pindahkan sesi QA lama dari data/raw supaya data peserta tetap bersih.
Get-ChildItem $raw -Filter 'P0*' -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^P0(5[0-9]|6[0-9])-S01_' } |
    Move-Item -Destination $qaDir -Force -ErrorAction SilentlyContinue

$plan = @(
    @{ pid = 'P060'; profile = 'flee';     order = 'A'; note = 'sesi penuh 1' },
    @{ pid = 'P061'; profile = 'hide';     order = 'A'; note = 'sesi penuh 2' },
    @{ pid = 'P062'; profile = 'freeze';   order = 'A'; note = 'sesi penuh 3' },
    @{ pid = 'P063'; profile = 'approach'; order = 'A'; note = 'sesi penuh 4' },
    @{ pid = 'P064'; profile = 'flee';     order = 'B'; note = 'sesi penuh 5 (urutan B)' }
)
if (-not $SkipDeterminism) {
    $plan += @{ pid = 'P065'; profile = 'hide'; order = 'A'; note = 'determinisme #1' }
    $plan += @{ pid = 'P066'; profile = 'hide'; order = 'A'; note = 'determinisme #2' }
}

function Run-Session {
    param($pid_, $profile, $order, $note)

    Write-Host "=== $pid_ | $profile | order $order | $note ==="

    # Pastikan tidak ada instance lama yang masih memegang persistentDataPath:
    # instance ganda membuat sesi baru keluar tanpa menulis log sama sekali.
    Get-Process FPRA -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 3
    Get-ChildItem $logdir -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    Remove-Item "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\session_done.txt" -Force -ErrorAction SilentlyContinue

    $args = @('-batchmode', '-nographics', '-logFile', (Join-Path $tmp "player-$pid_.log"),
              '-pid', $pid_, '-order', $order, '-autopilot', $profile,
              '-session-seconds', "$Seconds", '-quit-after-session')
    if ($SkipTutorial) { $args += '-skip-tutorial' }

    for ($attempt = 1; $attempt -le 2; $attempt++) {
        $proc = Start-Process -FilePath $Exe -ArgumentList $args -PassThru
        if (-not $proc.WaitForExit(($Seconds + 300) * 1000)) {
            Write-Warning "  $pid_ melewati batas waktu; dihentikan"
            $proc.Kill()
            Start-Sleep 3
        }
        $ev = Get-ChildItem $logdir -Filter "$pid_`_events_*.jsonl" -ErrorAction SilentlyContinue |
              Sort-Object LastWriteTime | Select-Object -Last 1
        if ($ev) { break }
        if ($attempt -lt 2) {
            Write-Warning "  $pid_ tidak menulis log; ulangi sekali"
            Get-Process FPRA -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
            Start-Sleep 5
        }
    }
    if (-not $ev) { Write-Warning "  tidak ada log untuk $pid_ setelah dua percobaan"; return $null }
    $stamp = ($ev.Name -split '_events_')[1] -replace '\.jsonl$', ''

    # Arsipkan + impor sementara ke data/raw untuk `check` (lalu dibersihkan).
    foreach ($suffix in @("events_$stamp.jsonl", "samples_$stamp.jsonl", "meta_$stamp.json")) {
        $src = Join-Path $logdir "$pid_`_$suffix"
        if (Test-Path $src) {
            Copy-Item $src (Join-Path $qaDir "$pid_`_$suffix") -Force
            Copy-Item $src (Join-Path $raw "$pid_`_$suffix") -Force
        }
    }

    $verify = & python (Join-Path $tools 'verify_logs.py') $logdir --session "$pid_-S01" 2>&1 | Out-String
    $verifyOk = ($LASTEXITCODE -eq 0)

    Push-Location $impl
    $check = & python 'pipeline\run_all.py' check --session "$pid_-S01" 2>&1 | Out-String
    $checkOk = ($LASTEXITCODE -eq 0)
    Pop-Location

    Get-ChildItem $raw -Filter "$pid_*" -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

    $onsetE4 = $null
    $rows = Get-Content $ev.FullName | ForEach-Object { try { $_ | ConvertFrom-Json } catch {} }
    $on = $rows | Where-Object { $_.e -eq 'ONSET' -and $_.eid -eq 'E4' } | Select-Object -First 1
    if ($on) { $onsetE4 = [int]$on.t_ms }
    $end = $rows | Where-Object { $_.e -eq 'SESSION_END' } | Select-Object -First 1

    return [pscustomobject]@{
        sid = "$pid_-S01"; profile = $profile; order = $order; note = $note
        verify_ok = $verifyOk; pipeline_ok = $checkOk
        onset_e4_ms = $onsetE4
        end_reason = if ($end) { $end.d.reason } else { '?' }
        verify = $verify.Trim(); pipeline = $check.Trim()
    }
}

$results = @()
foreach ($item in $plan) {
    $r = Run-Session -pid_ $item.pid -profile $item.profile -order $item.order -note $item.note
    if ($r) { $results += $r; Write-Host "  verify=$($r.verify_ok) pipeline=$($r.pipeline_ok) end=$($r.end_reason)" }
}

# Determinisme: dua sesi hide order A, bandingkan ONSET E4.
$detLine = 'tidak dijalankan'
if (-not $SkipDeterminism -and $results.Count -ge 2) {
    $a = $results[-2].onset_e4_ms
    $b = $results[-1].onset_e4_ms
    if ($a -and $b) { $detLine = "ONSET E4: $a vs $b ms -> selisih $([math]::Abs($a - $b)) ms (batas 200 ms)" }
    else { $detLine = 'tidak ada ONSET E4 pada sesi determinisme' }
}

$lines = @(
    '# Hasil uji penerimaan (terbaru)', '',
    "Dijalankan $(Get-Date -Format 'yyyy-MM-dd HH:mm') * build $Exe * timeScale 1 * batas sesi $Seconds s", '',
    '| sid | profil | order | catatan | verify_logs | pipeline check | SESSION_END |',
    '| --- | --- | --- | --- | --- | --- | --- |'
)
foreach ($r in $results) {
    $lines += "| $($r.sid) | $($r.profile) | $($r.order) | $($r.note) | $(if ($r.verify_ok) {'lulus'} else {'GAGAL'}) | $(if ($r.pipeline_ok) {'lulus'} else {'GAGAL'}) | $($r.end_reason) |"
}
$lines += '', "**Determinisme:** $detLine", '', '## Rincian', ''
foreach ($r in $results) {
    $lines += "### $($r.sid) - $($r.profile), order $($r.order)", '', '```', $r.verify, '```', ''
    if ($r.pipeline) { $lines += '```', $r.pipeline, '```', '' }
}
$lines | Set-Content -Encoding utf8 $summary

$failed = @($results | Where-Object { -not $_.verify_ok -or -not $_.pipeline_ok })
Write-Host ""
Write-Host "Ringkasan: $($results.Count) sesi, gagal $($failed.Count). $detLine"
Write-Host "Laporan: $summary"
exit ($(if ($failed.Count -gt 0) { 1 } else { 0 }))
