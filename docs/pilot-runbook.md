# Runbook pilot → kunci ambang → data utama

Urutan ini yang menjamin data 85 partisipan tidak sia-sia. Jangan melewati butir 1–4.

## 0. Prasyarat

- Build final: `powershell -File Tools/run_acceptance.ps1` memakai `Build/FPRA.exe`
  (dibuat dengan `-executeMethod FfhfGame.EditorTools.ProjectBuilder.BuildWindows`).
- `implementation/data/raw` **kosong** (data peserta nanti masuk ke sini; sesi QA
  diarsipkan ke `implementation/data/qa_acceptance/`).
- Satu PC lab, satu akun operator, resolusi 1920×1080.

## 1. Uji mesin (tanpa manusia, ± 2 jam)

```powershell
powershell -File Tools/run_acceptance.ps1 -Seconds 900
```

Menjalankan 5 sesi penuh (flee/hide/freeze/approach order A + flee order B) dan
2 sesi identik untuk determinisme. Setiap sesi harus:

- `verify_logs` **0 pelanggaran**,
- `run_all.py check` → **`valid: true`**,
- `SESSION_END` = `complete` (bukan `quit`).

Determinisme lulus bila selisih `ONSET` E4 antara dua sesi hide < 200 ms.
Hasil ditulis ke `docs/acceptance-results-latest.md`.

**Kriteria berhenti:** kalau ada satu sesi gagal `check`, jangan lanjut ke pilot.
Periksa `docs/qa-report.md` §10 dan log `.tmp/player-<sid>.log`.

**Penting soal lingkungan:** jalankan dari jendela PowerShell interaktif di PC lab,
bukan dari sesi otomatis/agent. Proses game 15 menit yang berjalan di latar belakang
tanpa jendela dapat ditangguhkan Windows (CPU ~0, log berhenti) sehingga sesi
tampak "tidak menulis log". Skrip kini menghentikan instance lama dan mengulang
sekali, tetapi lingkungan interaktif tetap paling andal.

## 2. Pilot manusia (n = 10, ± 2 hari)

Tujuan: kalibrasi ambang, uji keseimbangan 4 kategori, uji FPS PC lab, dan uji SOP.

Per sesi (50–60 menit):

1. BFI-44/BSSS-8 diisi **sebelum** bermain (di luar game).
2. Operator memasukkan `P0xx` + kondisi urutan **hasil daftar acak berblok**;
   daftar dibuat dengan seed dan diunggah ke OSF **sebelum** sesi pertama.
3. Jelaskan: bukan ujian, empat cara merespons, jeda boleh kapan saja.
4. Main → debrief → **AKHIRI SESI**.
5. Setelah keluar, jalankan:

```powershell
python Tools\verify_logs.py "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\Logs" --session P0xx-S01
powershell -File Tools\import_session.ps1 -SessionId P0xx-S01 -RunCheck
```

6. Isi `implementation/data/selfreport.csv` (6 baris: E1–E6, `fear_1_7`, SAM) dan
   `implementation/data/traits.csv` (BFI O/C/E/A/N, BSSS, pengalaman horor, jam
   game, `tutorial_time_s`, `order`, demografi).
7. Catat FPS median dari `notes` meta dan keluhan apa pun.

Setelah 10 sesi, hitung:

```powershell
cd implementation
python pipeline\run_all.py audit
python pipeline\run_all.py extract
```

Yang dilihat **hanya**: distribusi kategori per encounter (target 15–45 %),
FPS median/p10, proporsi sesi valid, dan masalah operasional. **Jangan** melihat
korelasi dengan Big Five.

## 3. Kunci ambang (1 perintah)

Kalau pilot menunjukkan ambang desain sudah memadai (biasanya ya: `W`, `A`, radius
onset, freeze minimum berasal dari proposal), jalankan:

```powershell
powershell -File Tools/lock_thresholds.ps1 -Yes -Note "setelah pilot n=10; tanpa perubahan nilai desain"
```

Perintah ini:

- menulis `locked: true` + `locked_at` di `pipeline/thresholds.json`,
- menghitung SHA-256 dan menambahkannya ke `docs/03_register_ambang.md`,
- menyimpan salinan beku `docs/thresholds.locked.json` di proyek Unity,
- commit + tag `v1.0.0-locked` (bila proyek Unity adalah repositori git).

Kalau pilot memaksa mengubah nilai (mis. `freeze_min_duration_s`), ubah **satu kali**
sebelum mengunci, catat alasannya di register, dan **jangan** mengubahnya lagi
setelah data utama dimulai.

Unggah hash + tanggal ke OSF (pra-registrasi). Setelah ini instrumen beku.

## 4. Data utama (85 sesi, 3–4 minggu)

- Build yang dipakai = build yang sama dengan pilot, `-build-hash <7 char commit>`.
- Setiap sesi diimpor dengan `Tools/import_session.ps1 -SessionId ... -RunCheck`.
- Setiap hari: `python pipeline/run_all.py audit` → pantau `sessions_integrity.csv`.
- Sesi gagal **dicatat alasannya, tidak dihapus** (bahan diagram CONSORT).
- Jangan membuka korelasi Big Five sebelum data lengkap.

## 5. Setelah data lengkap (analisis)

```powershell
cd implementation
python pipeline\run_all.py all --no-synth
```

Keluaran: `out/sessions_integrity.csv`, `out/features_encounter.csv`,
`out/features_participant.csv`, `out/results/report.md` (RM1–RM4), dan tabel
`rm1_*` … `rm4_*` siap ditempel ke bab hasil.

## 6. Yang dilaporkan, bukan disembunyikan

- sesi tidak valid beserta alasannya (RM1),
- encounter tanpa onset,
- kategori yang muncul < 15 % (desain timpang),
- fitur yang seluruhnya NaN,
- FPS p10 PC lab,
- fitur yang konstan. `fl_route_escape` sudah diperbaiki lewat koridor kabur;
  `an_route_available` masih bisa jarang dan harus dilaporkan.
