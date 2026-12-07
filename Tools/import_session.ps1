# Impor sesi dari persistentDataPath ke data/raw lalu jalankan check pipeline.
#
# Contoh:
#   pwsh Tools/import_session.ps1 -SessionId P001-S01
#   pwsh Tools/import_session.ps1 -SessionId P001-S01 -RunCheck
#
# Agen I butir 7.7 butir 5. Menyalin TIGA berkas dengan stempel yang sama, tidak
# menimpa sesi lain (kalau nama sudah ada, berkas diberi akhiran -dup agar
# tidak ada data yang hilang diam-diam).

param(
    [Parameter(Mandatory = $true)][string]$SessionId,
    [string]$Source = "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\Logs",
    [string]$Dest,
    [switch]$RunCheck
)

$ErrorActionPreference = 'Stop'
$tools = $PSScriptRoot
$unityRoot = Split-Path $tools -Parent
$impl = Join-Path $unityRoot '..\..\implementation' | Resolve-Path -ErrorAction SilentlyContinue
if (-not $impl) { throw "Folder implementation tidak ditemukan di $unityRoot\..\implementation" }
$impl = $impl.Path
if (-not $Dest) { $Dest = Join-Path $impl 'data\raw' }

if (-not (Test-Path $Source)) { throw "Folder log tidak ditemukan: $Source" }
New-Item -ItemType Directory -Force -Path $Dest | Out-Null

$events = Get-ChildItem -Path $Source -Filter "$SessionId`_events_*.jsonl" | Sort-Object LastWriteTime | Select-Object -Last 1
if (-not $events) { throw "Tidak ada events untuk $SessionId di $Source" }
$stamp = ($events.Name -split '_events_')[1] -replace '\.jsonl$', ''
$names = @(
    "$SessionId`_events_$stamp.jsonl",
    "$SessionId`_samples_$stamp.jsonl",
    "$SessionId`_meta_$stamp.json"
)

$copied = @()
foreach ($name in $names) {
    $src = Join-Path $Source $name
    if (-not (Test-Path $src)) { throw "Berkas tidak lengkap: $name" }
    $target = Join-Path $Dest $name
    if (Test-Path $target) {
        $target = Join-Path $Dest ($name -replace '(\.[^.]+)$', '-dup$1')
    }
    Copy-Item $src $target
    $copied += $target
    Write-Host "disalin: $target"
}

if ($RunCheck) {
    Push-Location $impl
    try {
        python (Join-Path $impl 'pipeline\run_all.py') check --session $SessionId
        $code = $LASTEXITCODE
    }
    finally { Pop-Location }
    if ($code -ne 0) { Write-Warning "check --session $SessionId tidak valid (exit $code)" }
    exit $code
}
