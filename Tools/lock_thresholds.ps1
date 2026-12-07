# Kunci ambang fitur satu perintah (Agen I / pemilik proyek).
#
# Menjalankan prosedur docs/03_register_ambang.md:
#   1. set `locked: true` + `locked_at` di pipeline/thresholds.json
#   2. hitung SHA-256 dan tulis ke docs/03_register_ambang.md
#   3. simpan salinan beku di proyek Unity (docs/thresholds.locked.json)
#   4. commit + tag `v1.0.0-locked` bila folder berada dalam repositori git
#
# Contoh:
#   powershell -File Tools/lock_thresholds.ps1 -Yes
#   powershell -File Tools/lock_thresholds.ps1 -Yes -Note "setelah pilot 10 sesi"
#
# JANGAN dijalankan sebelum pilot selesai: setelah terkunci, mengubah ambang
# menjadikan data utama tidak sah menurut janji pra-registrasi.

param(
    [switch]$Yes,
    [string]$Note = '',
    [string]$UnityVersion = '2022.3.62f3'
)

$ErrorActionPreference = 'Stop'
$tools = $PSScriptRoot
$unityRoot = Split-Path $tools -Parent
$impl = (Resolve-Path (Join-Path $unityRoot '..\..\implementation')).Path
$thresholds = Join-Path $impl 'pipeline\thresholds.json'
$register = Join-Path $impl 'docs\03_register_ambang.md'
$lockedCopy = Join-Path $unityRoot 'docs\thresholds.locked.json'

if (-not (Test-Path $thresholds)) { throw "thresholds.json tidak ditemukan: $thresholds" }
if (-not $Yes) { throw "Tambahkan -Yes untuk benar-benar mengunci. Perintah ini tidak dapat dibatalkan." }

$json = Get-Content $thresholds -Raw -Encoding UTF8 | ConvertFrom-Json
if ($json.locked -eq $true) {
    Write-Host "Ambang SUDAH terkunci pada $($json.locked_at). Tidak ada perubahan."
    exit 0
}

$now = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
$json.locked = $true
$json.locked_at = $now
if ($note) { $json.locked_note = $Note }
$json | ConvertTo-Json -Depth 10 | Set-Content -Encoding utf8 $thresholds

$bytes = [System.IO.File]::ReadAllBytes($thresholds)
$sha = [System.Security.Cryptography.SHA256]::Create()
$hash = ([System.BitConverter]::ToString($sha.ComputeHash($bytes)) -replace '-', '').ToLowerInvariant()

Copy-Item $thresholds $lockedCopy -Force

$table = @()
$json.PSObject.Properties | Where-Object { $_.Name -notlike '_*' -and $_.Name -notin @('version','locked','locked_at','locked_note') } |
    ForEach-Object { $table += "| ``$($_.Name)`` | $($_.Value) |" }

$section = @"

## Penguncian (otomatis, $now)

- **Hash SHA-256**: ``$hash``
- **Versi Unity**: $UnityVersion
- **Catatan**: $($Note)
- Salinan beku: ``Game/FPRA/docs/thresholds.locked.json``

| Parameter | Nilai terkunci |
| --- | --- |
$($table -join "`n")
"@

Add-Content -Path $register -Value $section -Encoding UTF8

Write-Host "Ambang terkunci. SHA-256 = $hash"
Write-Host "Register diperbarui: $register"
Write-Host "Salinan beku: $lockedCopy"

# Commit + tag bila ada repositori git (proyek Unity).
Push-Location $unityRoot
try {
    git rev-parse --is-inside-work-tree *> $null
    if ($LASTEXITCODE -eq 0) {
        git add docs/thresholds.locked.json
        git -c user.name="FFHF Integrator" -c user.email="integrator@local" commit -q -m "lock: ambang fitur $($json.version) (sha256 $hash)"
        git tag -f v1.0.0-locked -m "Ambang terkunci; data utama dimulai"
        Write-Host "Commit + tag v1.0.0-locked dibuat di repositori Unity."
    } else {
        Write-Host "Bukan repositori git; lewati commit/tag. Catat hash di OSF secara manual."
    }
}
finally { Pop-Location }

Write-Host ""
Write-Host "Langkah berikutnya: unggah hash + tanggal ke OSF (pra-registrasi), lalu mulai data utama."
