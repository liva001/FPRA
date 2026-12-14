# Panduan Pengumpulan & Pengolahan Data — FPRA (FFHF × Big Five)

**Untuk** Muhammad Khalifa Buana · **Proyek** Game horor sebagai instrumen ukur FFHF ·
**Build acuan** `v1.1.0-rc` (commit `f65ebdc`)

Dokumen ini adalah alur kerja lengkap: dari memastikan instrumen bekerja, mengambil
data pilot, mengunci ambang, mengumpulkan 85 sesi, sampai menghasilkan tabel RM1–RM4
untuk skripsi. Semua perintah ditulis untuk **Windows PowerShell** dan dijalankan dari
folder proyek Unity (`Game\FPRA`) kecuali disebutkan lain.

> **Aturan emas:** data yang tidak valid lebih buruk daripada fitur game yang tidak
> jadi. Kalau harus memilih antara "terlihat keren" dan "terukur", pilih terukur.

---

## 0. Ringkasan alur

```
A. Uji mesin (5 sesi + determinisme)        ± 2 jam      [tanpa manusia]
B. Pilot manusia (n = 10)                   ± 2 hari
C. Kunci ambang + hash ke OSF + build final  ± 1 jam
D. Data utama (85 sesi)                     ± 3–4 minggu
E. Penyiapan data (audit + impor + entri)   ± 3 hari
F. Analisis RM1–RM4                         ± 3 hari
G. Penulisan bab 3–5                        ± 2 minggu
```

Jangan lompat dari A ke D. Setiap fase punya kriteria berhenti sendiri.

---

## 1. Persiapan

### 1.1 Perangkat lunak dan lokasi

| Hal | Nilai |
| --- | --- |
| Unity | **2022.3.62f3** (jangan ganti di tengah penelitian) |
| Proyek | `C:\...\MetopenResearch\Game\FPRA` |
| Build | `Game\FPRA\Build\FPRA.exe` |
| Pipeline | `MetopenResearch\implementation\pipeline\` |
| Log sesi | `%USERPROFILE%\AppData\LocalLow\FFHF Research\FPRA\Logs\` |
| Data mentah pipeline | `implementation\data\raw\` |
| Data QA | `implementation\data\qa_acceptance\` |
| Keluaran analisis | `implementation\out\` dan `implementation\out\results\` |

Buka folder log cepat: `Win+R` → tempel
`%USERPROFILE%\AppData\LocalLow\FFHF Research\FPRA\Logs` → Enter.

### 1.2 Struktur folder yang harus dipahami

```
implementation\
  data\
    raw\                 <- HANYA sesi peserta (3 berkas per sesi)
    raw_synth\           <- arsip data sintetis (jangan dipakai untuk analisis nyata)
    qa_acceptance\       <- arsip sesi uji mesin
    selfreport.csv       <- skor takut per encounter (diisi operator)
    traits.csv           <- BFI, BSSS, demografi, keterampilan tutorial
  pipeline\              <- kode analisis (JANGAN diubah setelah data utama mulai)
  out\                   <- keluaran otomatis
Game\FPRA\
  Build\FPRA.exe
  Tools\                 <- validator, impor, uji penerimaan, kunci ambang
  docs\                  <- kontrak, QA, ADR, panduan ini
```

### 1.3 Bangun ulang (hanya bila perlu)

```powershell
# dari folder Game\FPRA — membangun ulang tag/layer/prefab/adegan
& "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe" `
  -batchmode -nographics -quit -projectPath (Get-Location).Path `
  -logFile ..\..\.tmp\build_scenes.log `
  -executeMethod FfhfGame.EditorTools.ProjectBuilder.BuildFromCommandLine

# build player Windows
& "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe" `
  -batchmode -nographics -quit -projectPath (Get-Location).Path `
  -logFile ..\..\.tmp\build_player.log `
  -executeMethod FfhfGame.EditorTools.ProjectBuilder.BuildWindows
```

Jangan menjalankan dua instance Unity/pemain pada proyek yang sama.

### 1.4 Cek cepat bahwa semuanya siap

```powershell
# 1) build ada
Test-Path .\Build\FPRA.exe

# 2) game bisa menulis log (mainkan 1 menit, lalu keluar lewat menu jeda -> Akhiri sesi)
.\Build\FPRA.exe

# 3) tiga berkas muncul
Get-ChildItem "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\Logs" | Select-Object Name,Length

# 4) validator bisa membaca
python Tools\verify_logs.py "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\Logs"
```

---

## 2. Fase A — Uji penerimaan mesin (tanpa manusia)

**Tujuan:** membuktikan rantai game → log → pipeline bekerja, deterministik, dan
lolos skema sebelum menghabiskan waktu 10 peserta pilot.

### 2.1 Jalankan

```powershell
# 5 sesi penuh (flee/hide/freeze/approach order A + flee order B) + 2 sesi determinisme
powershell -File Tools\run_acceptance.ps1 -Seconds 1400
```

Catatan: `-Seconds 1400` memberi ruang untuk profil `hide` yang memang lebih lambat
(berhenti di lemari). Sesi `flee` biasanya selesai ± 10 menit dan berakhir
`SESSION_END reason=complete`.

### 2.2 Kriteria lulus untuk setiap sesi

| Pemeriksaan | Lulus bila |
| --- | --- |
| `verify_logs.py` | **0 pelanggaran** |
| `run_all.py check` | **`valid: true`** |
| `meta.status` | `closed` |
| `SESSION_END` | `reason = complete` (bukan `quit`) |
| Encounter | 6/6 untuk sesi penuh |
| Determinisme | selisih `ONSET` E4 dua sesi `hide` **< 200 ms** |

Hasil otomatis ditulis ke `docs\acceptance-results-latest.md`.

### 2.3 Kalau gagal

| Gejala | Arti | Tindakan |
| --- | --- | --- |
| Sesi tidak menulis log sama sekali | instance game lama masih hidup | tutup semua `FPRA.exe`, ulangi |
| `E6: ENCOUNTER_END tidak ada` | level ditutup sebelum encounter selesai | sudah diperbaiki di build `v1.1.0-rc`; pastikan build terbaru |
| `duplikasi_event` | dua event sejenis < 50 ms | laporkan; jangan "diakali" dengan mengubah ambang |
| `celah_waktu` > 2 s | frame berat / proses ditangguhkan | jalankan di jendela interaktif, bukan latar belakang |
| `sesi_terpotong` | game ditutup paksa | pastikan keluar lewat **AKHIRI SESI** di debrief |

**Jangan lanjut ke Fase B sebelum semua sesi di atas lulus.**

---

## 3. Fase B — Pilot manusia (n = 10)

**Tujuan:** kalibrasi ambang, uji keseimbangan empat kategori respons, ukur FPS PC lab,
dan uji SOP. **Bukan** untuk menguji hipotesis.

### 3.1 Sebelum pilot

1. Siapkan BFI-44 dan BSSS-8 (kertas/online, **di luar game**).
2. Buat **daftar urutan A/B berblok 4** dengan seed; simpan dan unggah ke OSF
   **sebelum** sesi pertama.
3. Siapkan lembar operator (lihat §3.4) dan lembar `fear_1_7` + SAM per encounter.
4. Pastikan `implementation\data\raw\` kosong.

### 3.2 Alur satu sesi (50–60 menit)

| Menit | Bagian | Yang dilakukan operator |
| --- | --- | --- |
| 0–10 | Consent + BFI-44/BSSS-8 | **sebelum** bermain; tidak ada nama/NIM |
| 10–15 | Instruksi | "ini bukan ujian"; jelaskan 4 cara merespons; jeda boleh kapan saja |
| 15–20 | Boot + tutorial | masukkan kode `P0xx` + order; pemain menyelesaikan 4 langkah |
| 20–40 | E1–E6 | diam, jangan mengomentari; catat waktu mulai/selesai |
| 40–45 | Skala takut per encounter | tanyakan **di jeda antar-encounter**, bukan di tengah encounter |
| 45–50 | Debrief | pemain menekan **AKHIRI SESI** |
| 50–55 | Arsip | impor berkas (lihat §3.5), catat FPS dan insiden |

**Jeda:** peserta boleh menekan Esc kapan saja, termasuk di tengah encounter. Jeda
diukur (`pz_count`, `pz_total_s`, `pz_frac`) dan dihitung sebagai perilaku menghindar
(flight), bukan freeze. Operator **tidak** bertanya apa pun selama jeda.

### 3.3 Kondisi urutan

- A = E1→E6, B = E6→E1. Isi encounter identik (bentuk salib simetris 180°).
- Alokasi mengikuti daftar acak berblok 4 (2 A, 2 B) yang sudah dibuat sebelum sesi 1.
- Jangan menggeser urutan karena peserta tidak hadir; lanjutkan daftar.

### 3.4 Lembar operator (cetak satu per sesi)

```
Tanggal/jam   : ........  Operator: ........
Kode peserta  : P0__       Order: A / B
Mulai sesi    : ....      Selesai: ....
FPS median    : .... (dari notes meta)   FPS p10: ....
Jumlah jeda   : ....      Total jeda: .... s
Encounter     : E1 E2 E3 E4 E5 E6   (coret yang tidak selesai)
Skor takut    : E1 __ E2 __ E3 __ E4 __ E5 __ E6 __   (1–7)
SAM           : valence __ arousal __ per encounter
Insiden       : ................................................
```

### 3.5 Setelah setiap sesi pilot

```powershell
# 1) validasi skema + kelengkapan
python Tools\verify_logs.py "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\Logs" --session P001-S01

# 2) salin ke data/raw dan jalankan check pipeline
powershell -File Tools\import_session.ps1 -SessionId P001-S01 -RunCheck
```

Isi dua berkas:

**`implementation\data\selfreport.csv`** — 6 baris per peserta:

```
pid,eid,fear_1_7,sam_valence,sam_arousal,fear_retro,order_position
P001,E1,4,3,6,,1
P001,E2,5,2,7,,2
...
```

**`implementation\data\traits.csv`** — 1 baris per peserta (header persis satu baris):

```
pid,order,age,gender,hours_horror_week,horror_experience_1_5,gaming_hours_week,bfi_O,bfi_C,bfi_E,bfi_A,bfi_N,bsss_total,tutorial_time_s,tutorial_attempts,alpha_bfi_N
```

`tutorial_time_s` diambil dari event `TUTORIAL_END`:

```python
python -c "import json,glob,os; p=sorted(glob.glob(os.path.expanduser(r'~\AppData\LocalLow\FFHF Research\FPRA\Logs\P001-S01_events_*.jsonl')))[-1]; e=[json.loads(l) for l in open(p,encoding='utf-8') if l.strip()]; t=next((x for x in e if x['e']=='TUTORIAL_END'),None); enc=[x['eid'] for x in e if x['e']=='ENCOUNTER_END']; print('tutorial_s=',round(t['d']['dur_s'],1) if t else None,'| enc=',enc)"
```

### 3.6 Yang diperiksa setelah 10 pilot

```powershell
cd ..\..\implementation
python pipeline\run_all.py audit
python pipeline\run_all.py extract
```

Lihat **hanya**:

| Metrik | Target | Kalau tidak tercapai |
| --- | --- | --- |
| Persen sesi valid | ≥ 80 % | perbaiki SOP/PC, bukan ambang |
| Distribusi kategori per encounter | tiap kategori 15–45 % | pertimbangkan perbaikan desain **sebelum** mengunci |
| FPS median / p10 | median ≥ 50, p10 dilaporkan | turunkan kualitas grafis; catat |
| Durasi sesi | 50–60 menit | sesuaikan jeda/penghubung |

**Jangan** melihat korelasi dengan Big Five pada tahap ini.

---

## 4. Fase C — Kunci ambang, pra-registrasi, build final

Dilakukan **setelah** pilot dan **sebelum** peserta pertama data utama.

### 4.1 Kalau ambang desain memadai (biasanya ya)

```powershell
powershell -File Tools\lock_thresholds.ps1 -Yes -Note "setelah pilot n=10; nilai desain dipertahankan"
```

Perintah ini:

1. menulis `locked: true` + `locked_at` di `implementation\pipeline\thresholds.json`,
2. menghitung **SHA-256** dan menambahkannya ke `docs\03_register_ambang.md`,
3. menyimpan salinan beku `Game\FPRA\docs\thresholds.locked.json`,
4. membuat commit + tag **`v1.0.0-locked`**.

### 4.2 Kalau pilot memaksa mengubah satu nilai

Ubah **sekali**, sebelum mengunci, dan tulis alasannya di register. Contoh: bila
`freeze_min_duration_s` menghasilkan terlalu banyak freeze palsu pada pilot, ubah
sebelum lock — bukan setelah melihat korelasi.

### 4.3 Pra-registrasi

Unggah ke OSF: hash `thresholds.json`, tanggal, rancangan analisis (RM1–RM4), daftar
urutan A/B. Ini yang membuat klaim "ambang dikunci" bisa diverifikasi orang lain.

### 4.4 Build final

Build ulang dan sertakan hash commit agar tercatat di `meta.json`:

```powershell
# build ulang dengan hash (7 karakter commit)
# lalu jalankan game dengan argumen:
.\Build\FPRA.exe -build-hash <7char>
```

Untuk sesi operator normal, tambahkan `-build-hash` pada shortcut/argumen game.
Jika tidak diisi, `meta.build_hash` bernilai `dev`.

---

## 5. Fase D — Pengumpulan data utama (85 sesi)

### 5.1 Per sesi (operator)

1. Isi BFI-44/BSSS-8 **sebelum** bermain.
2. Jalankan game: masukkan `P001`–`P085` sesuai daftar + order A/B.
3. Pastikan pemain keluar lewat **AKHIRI SESI** di debrief.
4. Validasi + impor:

```powershell
python Tools\verify_logs.py "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\Logs" --session P0xx-S01
powershell -File Tools\import_session.ps1 -SessionId P0xx-S01 -RunCheck
```

5. Isi `selfreport.csv` dan `traits.csv` untuk peserta itu.
6. Catat insiden di lembar operator.

### 5.2 Setiap hari

```powershell
cd ..\..\implementation
python pipeline\run_all.py audit
```

Lihat `out\sessions_integrity.csv`. Tindakan:

| Temuan | Tindakan |
| --- | --- |
| `sesi_terpotong` | catat alasannya; **jangan hapus**; putuskan dipakai/tidak sesuai protokol |
| `encounter_kurang` | periksa apakah peserta melewati zona; catat |
| `celah_waktu` / `fps_rendah` | periksa PC; kalau berulang, hentikan pengumpulan dan perbaiki |
| `duplikasi_event` | laporkan bug; sesi itu ditandai |

Jangan membuka korelasi Big Five sebelum data lengkap.

### 5.3 Mingguan

- Cadangkan `implementation\data\` ke drive lain (zip + tanggal).
- Hitung kemajuan: jumlah sesi valid, jumlah peserta masuk analisis primer.
- Perbarui diagram CONSORT (sesi terkumpul → valid → dianalisis, beserta alasan gugur).

### 5.4 Penomoran

- Data peserta: `P001`–`P085` (jangan pernah menulis nama/NIM di mana pun).
- Sesi uji mesin: `P060`–`P099` hanya untuk QA; **jangan** dipakai peserta.
- `data\raw\` hanya berisi sesi peserta. Sesi QA di `data\qa_acceptance\`.

---

## 6. Fase E — Menyiapkan data untuk analisis

### 6.1 Cek kelengkapan

```powershell
cd ..\..\implementation

# jumlah sesi per pid
python -c "import glob,collections; c=collections.Counter(p.split('\\')[-1].split('_')[0] for p in glob.glob('data/raw/*_events_*.jsonl')); print(dict(sorted(c.items())))"

# baris selfreport & traits
python -c "import pandas as pd; sr=pd.read_csv('data/selfreport.csv'); tr=pd.read_csv('data/traits.csv'); print('selfreport', sr.shape, 'peserta', sr.pid.nunique()); print('traits', tr.shape, 'peserta', tr.pid.nunique())"
```

Yang harus cocok: jumlah pid di `raw`, `selfreport` (6 baris/pid), dan `traits`
(1 baris/pid).

### 6.2 Audit akhir

```powershell
python pipeline\run_all.py audit
```

Perhatikan `n_encounters_complete`, `median_fps`, `max_gap_s`, `reasons`.

### 6.3 Urutan jalankan (jangan dibalik)

```powershell
python pipeline\run_all.py all --no-synth
```

`--no-synth` **wajib**: tanpa itu pipeline membuat ulang data sintetis dan menimpa
`data/raw`. Perintah ini menjalankan:

1. `selftest` — cek fungsi statistik,
2. `audit` — integritas semua sesi → `out\sessions_integrity.csv`,
3. `extract` — 26 fitur per encounter → `out\features_encounter.csv`,
4. `aggregate` — rata-rata per partisipan + kategori dominan → `out\features_participant.csv`,
5. `analyze` — RM1–RM4 → `out\results\report.md` + tabel `rm*.csv`.

---

## 7. Fase F — Analisis RM1–RM4

### 7.1 Berkas keluaran dan artinya

| Berkas | Isi | Dipakai untuk |
| --- | --- | --- |
| `out\sessions_integrity.csv` | status tiap sesi + alasan gugur | RM1, diagram CONSORT |
| `out\features_encounter.csv` | 26 fitur per encounter | RM2, RM3, RM4 |
| `out\features_participant.csv` | rata-rata per peserta + proporsi kategori | RM3, RM4 |
| `out\onset_diagnostics.csv` | selisih onset game vs pipeline | validasi instrumen |
| `out\results\report.md` | tabel RM1–RM4 siap tempel | bab hasil |
| `out\results\rm1_*.csv` … `rm4_*.csv` | tabel mentah | lampiran |

### 7.2 RM1 — kesiapan instrumen

`rm1_ringkasan`: sesi terkumpul, sesi valid, persen valid, rata-rata skor takut,
persen takut ≥ 4, jumlah partisipan analisis primer.
`rm1_alasan_invalid`: alasan sesi gugur → masuk diagram CONSORT.
`rm1_takut_per_encounter`: rata-rata takut per E1–E6 → cek apakah intensitas naik.

Yang dilaporkan: **persen sesi valid** dan alasan gugur, bukan hanya jumlah akhir.

### 7.3 RM2 — validasi fitur

- **ICC 2,1 ≥ 0,5** dan **ICC 2,k ≥ 0,7** → fitur cukup stabil antar-encounter.
- **Korelasi fitur ↔ rasa takut** (arah sesuai teori; signifikansi tidak wajib).
- **Diskriminan flight vs hide**: `rho(fl_rad_vel, hd_frac) < 0,70`.
- **Distribusi aturan onset** (`visible` vs `radius`) dan **proporsi encounter tanpa onset**.

Yang dilaporkan jujur: fitur yang konstan atau hampir konstan (mis.
`an_route_available` bisa jarang bernilai 1) dan encounter tanpa onset.

### 7.4 RM3 — Big Five × fitur respons

- Spearman untuk `bfi_N`, `bfi_O` × enam fitur konfirmatori, dengan koreksi **Holm**
  dan **BH** dalam satu keluarga uji.
- Regresi berganda dengan kovariat: N, O, sensation seeking (`bsss_total`),
  pengalaman horor, keterampilan tutorial (`tutorial_time_s`), jam game, dan order B.
- Laporkan beta, SE, CI95, p mentah dan p terkoreksi, serta R²/adj-R².

### 7.5 RM4 — profil respons (klaster)

- k-means k = 2–6 pada 8 fitur terstandardisasi; pilih **silhouette** tertinggi.
- Uji stabilitas bootstrap (`rm4_stability.json`).
- Kruskal–Wallis: perbedaan trait antar-klaster (`rm4_kruskal.csv`).
- Profil klaster (`rm4_profile.csv`): rata-rata fitur per klaster.

Klaster bersifat **eksploratori**; jangan menuliskannya sebagai konfirmatori.

### 7.6 Yang harus masuk bab hasil

1. CONSORT sesi (terkumpul → valid → dianalisis, alasan gugur).
2. Tabel RM1.
3. Tabel RM2 (ICC, korelasi takut, diskriminan, onset).
4. Tabel RM3 (Spearman + regresi).
5. Tabel RM4 (pemilihan k, profil, Kruskal).
6. Analisis sensitivitas: order A vs B; peserta dengan 4 vs 6 encounter; dengan/tanpa
   jeda sebagai flight (`pz_frac`).

---

## 8. Fase G — Penulisan

| Bab | Isi | Sumber di proyek |
| --- | --- | --- |
| **Bab 3** | desain instrumen, 6 encounter, kontrak telemetri, ambang + hash, aturan validitas, rencana analisis, validasi perangkat lunak | `Game\FPRA\docs\telemetry-contract.md`, `qa-report.md`, `pilot-runbook.md`, `implementation\docs\01–04` |
| **Bab 4** | CONSORT, RM1–RM4 | `out\results\report.md` + tabel `rm*.csv` |
| **Bab 5** | interpretasi H1/H2, batasan | `qa-report.md` §6–7, ADR-002 |
| **Lampiran** | kontrak, register ambang, QA report, ADR, integrity sesi | `docs\`, `implementation\docs\` |

**Batasan yang wajib disebut** di bab diskusi:

- aturan onset bergantung arah pandang pemain (E3 bisa tercatat `radius`);
- `an_route_available` jarang bernilai 1 karena portal approach sering dilewati
  setelah onset;
- jeda dihitung sebagai flight (keputusan ADR-002), bukan freeze;
- satu PC lab, satu resolusi, tanpa seni/audio.

---

## 9. Troubleshooting

| Gejala | Sebab | Solusi |
| --- | --- | --- |
| `sesi Pxxx-S01 tidak ditemukan` saat `check` | berkas belum diimpor ke `data/raw` | `powershell -File Tools\import_session.ps1 -SessionId Pxxx-S01` |
| `PermissionError` saat `extract` | `out\features_*.csv` sedang dibuka Excel | tutup Excel, ulangi |
| Sesi `status: open` | game ditutup paksa / listrik | catat; pipeline menandai `sesi_terpotong` |
| Log tidak tercipta | instance game ganda | tutup semua `FPRA.exe`, ulangi |
| `meta.pid = P000` | kode di luar P001–P099 | masukkan kode yang benar |
| `check` valid tapi `selfreport` kurang | entri kuesioner belum lengkap | lengkapi `selfreport.csv` (6 baris/pid) |
| `RM3` kosong | `include_primary` = 0 atau n < 25 | cek `features_participant.csv`; pastikan ≥ 25 peserta valid |
| `RM4` "data tidak cukup" | peserta dengan fitur klaster lengkap < 20 | cek NaN pada fitur klaster; laporkan |
| FPS rendah di lab | grafis/PC | turunkan kualitas, catat; jangan mengubah ambang |
| Dua sesi pid sama | operator salah menomori | pisahkan; jangan pernah menimpa |

---

## 10. Aturan yang tidak boleh dilanggar

1. **Tanpa nama/NIM** di log, kuesioner, atau nama berkas — hanya `P0xx`.
2. **Satu build** untuk semua peserta data utama; catat `build_hash`.
3. **Ambang dikunci** sebelum data utama; setelah itu tidak diubah.
4. **Jangan menghapus sesi gagal** — catat alasannya (CONSORT).
5. **Jangan melihat korelasi Big Five** sebelum data lengkap.
6. **Jangan menambah event/field/ambang** tanpa ADR; kontrak ada di
   `docs\telemetry-contract.md`.
7. **Jangan menjalankan `run_all.py synth`** setelah data nyata ada (pakai `--no-synth`).
8. **Jangan menyalakan dua instance** game/Unity pada proyek yang sama.

---

## 11. Lampiran cepat

### 11.1 Tiga berkas per sesi

```
P001-S01_events_<stempel>.jsonl    <- peristiwa (25 tipe)
P001-S01_samples_<stempel>.jsonl   <- sampel 10 Hz selama encounter (15 field)
P001-S01_meta_<stempel>.json       <- identitas, status, durasi, notes
```

Stempel ketiga berkas harus sama. `meta.status`: `open` (belum/tidak ditutup) atau
`closed` (selesai normal).

### 11.2 Argumen game yang berguna

```
-pid P001          kode peserta
-order A|B         kondisi urutan
-build-hash <7>    hash commit (tercatat di meta)
-autopilot <profil>  QA: flee|hide|freeze|approach
-autopilot-pauses <detik>  QA: jeda otomatis sekali per encounter
-start-encounter E4  QA: mulai dari encounter tertentu
-session-seconds N  QA: batas durasi
-quit-after-session QA: keluar otomatis
```

### 11.3 26 fitur per encounter

| Kelompok | Fitur |
| --- | --- |
| Flight (4) | `fl_rad_vel`, `fl_away_frac`, `fl_route_escape`, `fl_speed` |
| Hide (5) | `hd_enter`, `hd_latency`, `hd_duration`, `hd_frac`, `hd_censored` |
| Freeze (4) | `fz_longest`, `fz_ttfi`, `fz_frac`, `fz_micro` |
| Fight (4) | `ft_item`, `ft_close_vel`, `ft_attacks`, `ft_frac_closing` |
| Antisipasi (6) | `an_still`, `an_scan`, `an_dark`, `an_speed`, `an_explore`, `an_route_available` |
| Jeda (3) | `pz_count`, `pz_total_s`, `pz_frac` |

### 11.4 Ambang (dari `pipeline\thresholds.json`)

| Parameter | Nilai |
| --- | --- |
| Interval sampel | 0,1 s (10 Hz) |
| Jendela pasca-kontak `W` | 10 s |
| Jendela antisipasi `A` | 10 s |
| Radius onset | 15 m |
| Freeze minimum | 1,5 s |
| Deadzone gerak / rotasi | 0,20 / 30 °/s |
| Gap maksimum sesi | 2 s |
| Minimal encounter valid | 5 dari 6 |

### 11.5 Checklist satu halaman (cetak)

```
[ ] BFI-44 + BSSS-8 diisi SEBELUM bermain
[ ] Kode peserta P0__ (bukan nama), order A/B sesuai daftar
[ ] Game dijelaskan: bukan ujian, 4 cara merespons, jeda boleh
[ ] Sesi selesai lewat AKHIRI SESI (bukan Alt+F4)
[ ] verify_logs: 0 pelanggaran
[ ] import_session: check valid: true
[ ] selfreport.csv: 6 baris
[ ] traits.csv: 1 baris (termasuk tutorial_time_s)
[ ] Lembar operator: FPS, jeda, skor takut, insiden
[ ] Cadangan harian
```
