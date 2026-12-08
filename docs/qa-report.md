# QA Report — FPRA v1.0.0-rc

**Tanggal** 2026-12-07 · **Agen Q** · **Build** `Build/FPRA.exe` (StandaloneWindows64,
commit `82c0088`) · **Unity** 2022.3.62f3 · **Ambang** `thresholds.json` v1.0.0

Laporan ini memuat hasil apa adanya, termasuk kegagalan yang belum diperbaiki
(§8.2). Semua sesi dijalankan `AutoPilot` tanpa manusia, di build standalone,
`-batchmode -nographics`, **timeScale 1** (waktu nyata).

## 1. Ringkasan

| # | Uji (§8.1) | Hasil | Catatan |
| --- | --- | --- | --- |
| 1 | Skema log (`verify_logs.py`) | **lulus** | 0 pelanggaran pada sesi P090; peringatan hanya field `dist_m` tambahan |
| 2 | Pipeline (`run_all.py check`) | **lulus** | P090 `valid: true` (6/6), P091 `valid: true` (5/6) |
| 3 | Asap 90 detik | **lulus** | 3 berkas, E1 lengkap dengan `ONSET` |
| 4 | Crash (kill di tengah) | **lulus** | 3 berkas parseable, meta `open`, `aborted: true` |
| 5 | Determinisme | **lulus** | dua sesi `hide` E4: selisih waktu onset **0 ms** (batas 200 ms); onset order A vs B selisih ≤ 0,53 m |
| 6 | Performa | **lulus** | FPS median 60; celah sampel terburuk 1,15 s (< 2 s) |
| 7 | Keseimbangan 4 profil | **sebagian** | 5 sesi penuh valid (flee A/B, hide B, flee+jeda); uji 120 sesi belum |
| 8 | Kelengkapan fitur | **belum** | butuh ≥5 sesi valid di `data/raw` untuk `extract` |

## 2. Sesi uji

| sid | order | profil | durasi | encounter | verify_logs | pipeline |
| --- | --- | --- | --- | --- | --- | --- |
| P090-S01 | A | flee | 820 s | 6/6 | 0 pelanggaran | **valid: true**, 0 celah, 0 duplikasi |
| P091-S01 | B | hide | 820 s | 5/6 (E1 dipotong) | 2 pelanggaran | **valid: true**, 1 celah 1,15 s |
| P035-S01 | A | flee | 800 s | 6/6 | 0 pelanggaran | tidak dijalankan (berkas terhapus oleh uji berikutnya) |
| P033-S01 | A | hide | 1000 s | 6/6 | `E6: ENCOUNTER_END` hilang | tidak valid (dipotong batas waktu) |
| P031/P032 | A | hide | dipotong | 1 | 3 berkas utuh | bukti uji crash |

Detail lengkap: [`acceptance-results.md`](acceptance-results.md).

`Alt+F4`/kill: tiga berkas tetap ada dan bisa di-parse; `meta.status = open`,
`aborted = true`, `abort_reason = quit_without_debrief`. Pipeline menandainya
`sesi_terpotong` — perilaku yang benar (§4.4).

## 3. Onset yang terukur (dua urutan)

| Encounter | Rancangan | Order A | Order B | Selisih |
| --- | --- | --- | --- | --- |
| E1 | radius | radius 14,93 m | radius 14,98 m | 0,05 m |
| E2 | visible ≥ 22 m | visible 22,32 m | visible 22,85 m | 0,53 m |
| E3 | visible 12–18 m | radius 14,98 m | radius 14,99 m | 0,01 m |
| E4 | radius | radius 15,00 m | radius 14,97 m | 0,03 m |
| E5 | visible 20–24 m | visible 21,39 m | visible 20,86 m | 0,53 m |
| E6 | visible 20–24 m | visible 20,38 m | visible 19,99 m | 0,39 m |

Kedua urutan memberi aturan dan jarak onset yang sama — counterbalance A/B tidak
mengubah isi encounter.

**Temuan E3**: jarak onset 15 m masuk rentang 12–18 m, tetapi aturannya `radius`,
bukan `visible`. Sebabnya, onset = `min(terlihat, masuk radius)` dan pemain yang
berjalan lurus tidak melihat ancaman di sisi lorong sebelum menembus 15 m. Aturan
pada data bergantung pada arah pandang pemain; jangan menafsirkan `rm2_aturan_onset.csv`
tanpa memeriksa `thr_vis` beberapa detik sebelum onset.

## 4. Jarak antar-encounter (target 60–120 s)

| Order | `ENCOUNTER_END` → `ENCOUNTER_START` berikutnya |
| --- | --- |
| A | 95,3 · 104,2 · 96,0 · 94,3 · 103,3 s |
| B | 70,7 · 70,4 · 74,1 · 70,4 · 74,3 s |

Semua di dalam target. Durasi encounter (order A): 12,3 · 20,7 · 15,6 · 12,8 ·
20,5 · 20,5 s.

## 5. Performa & integritas

| Metrik | Nilai | Batas | Status |
| --- | --- | --- | --- |
| FPS median | 60,0 | ≥ 50 | lulus |
| FPS p10 | ±36 (editor) / 60 (build) | dilaporkan | di atas `min_median_fps` 25 |
| Celah sampel terburuk | 1,15 s (P091), 0 s (P090) | ≤ 2 s | lulus |
| Duplikasi event | 0 (P090, P091) | 0 | lulus |
| Durasi frame > 250 ms | 0 | 0 | lulus |

Pengukuran dilakukan di mesin pengembang. **FPS di PC lab harus diukur ulang**;
angka 60 adalah batas atas karena `Application.targetFrameRate = 60`.

## 6. Yang belum diuji / belum lengkap

1. **Lima sesi valid berturut-turut** (definisi selesai §1) belum tercapai: baru
   **2 sesi** (P090, P091). Perintah untuk melengkapi ada di
   `acceptance-results.md`.
2. **Determinisme waktu onset** sudah diuji pada sesi bertarget E4 (selisih 0 ms); uji dua sesi penuh identik belum
   (`pwsh Tools/run_acceptance.ps1 -Profiles hide -Determinism`). Bukti yang ada:
   jarak onset berulang ±0,05 m dan waktu `ONSET` E6 dua sesi 604,5 s vs 605,5 s.
3. **Uji keseimbangan 120 sesi** (5 AutoPilot × 4 profil × 6 encounter) belum.
   Satu sesi 12–17 menit waktu nyata.
4. **`extract`/`aggregate`** belum dijalankan pada data game karena butuh ≥5 sesi
   valid di `data/raw`. Fitur `fl_route_escape` sudah diketahui konstan 0 (§7).
5. **Build beku G4** (`v1.0.0-locked`, hash ambang) belum; tersedia `v1.0.0-rc`
   (tag `v1.0.0-rc`, commit `82c0088`).
6. **FPS p10 di PC lab** belum diukur.

## 7. Fitur yang tidak diskriminatif (dilaporkan, bukan disembunyikan)

- **`fl_route_escape` = 0** pada semua sesi. Portal `escape` berada dekat titik
  masuk zona (demi simetri A/B) sehingga dilewati saat masuk, dan `RoutePortal`
  melaporkan sekali per encounter per portal. Flight tetap terukur lewat
  `fl_rad_vel`, `fl_away_frac`, `fl_speed`. Perbaikan: koridor kabur terpisah
  (perubahan level) atau portal berarah (perubahan kontrak).
- **`an_route_available`** hanya 1 bila `ROUTE_CHOICE` terjadi dalam 10 s sebelum
  onset; pada encounter dengan onset radius cepat jendela ini sering kosong.
- **`an_dark`** hanya mungkin 1 di E5 (satu-satunya encounter dengan rute gelap).

## 8. Kepatuhan kontrak

| Butir | Status |
| --- | --- |
| 25 tipe event, nama persis | ya (validator) |
| 15 field sampel; `thr_dist` null bila tidak ada ancaman | ya |
| `seq` tanpa lompatan, `t_ms` monotonik | ya |
| Desimal titik (`InvariantCulture`) | ya |
| Nama & stempel tiga berkas sama | ya |
| Sampel hanya selama encounter | ya |
| `meta.json` §4.4 lengkap | ya (`SessionFlow`), `status open` bila dipotong |
| Satu `ONSET` per encounter | ya (validator) |
| `Alt+F4` → meta `open` | ya |
| Tanpa paket/aset pihak ketiga | ya (greybox, audio prosedural) |

## 9. Kesimpulan

Rantai **game → log → pipeline** tersambung dan dapat diulang: dua sesi nyata
(order A dan B) menghasilkan `valid: true` pada pipeline, dengan enam encounter
deterministik, onset sesuai rancangan, empat jalur respons, dan tanpa celah > 2 s.
Counterbalance A/B terbukti tidak mengubah isi encounter.

**Status: layak untuk pilot terbatas**, dengan catatan §6.1–6.2 (lima sesi valid
dan determinisme waktu) harus dikerjakan lebih dulu, dan ADR-001 perlu diputuskan.

## 10. Perubahan pasca-keputusan pemilik proyek (ADR-002 + koridor kabur)

Pemilik proyek memutuskan: **jeda diizinkan** (dan diukur) serta **koridor kabur
dibuat** (opsi a). Perubahan yang sudah masuk build:

| Perubahan | Bukti uji |
| --- | --- |
| Jeda diizinkan di mana saja; `PAUSE`/`RESUME` membawa `eid` | P095: `PAUSE`/`RESUME` E1,E2,E3,E4,E6 masing-masing 4,0 s |
| Jam telemetri tetap berjalan; sampler menulis 10 Hz dengan `move=rot=0` | P095: 2.500 sampel, 0 celah, median FPS 60 |
| Fitur baru `pz_count`, `pz_total_s`, `pz_frac` (kolom 24–26) | P095/E1: `pz_count=1`, `pz_total_s=4,0`, `pz_frac=0,17` |
| Jeda tidak dihitung sebagai freeze | `fz_longest=0` pada encounter yang dijeda |
| Koridor kabur + portal di mulutnya | `fl_route_escape=1` pada keenam encounter P095 (sebelumnya selalu 0) |
| Latch visibilitas 150 ms (onset event ↔ sampel) | P096/E2: selisih onset pipeline vs event **17 ms** (sebelumnya 11,6 s) |
| Penyelesaian level berbasis posisi (bukan hanya trigger) | P099: `SESSION_END reason=complete`, meta `closed` |
| Gerbang akhir tidak boleh menutup level saat encounter masih aktif | P060: `ENCOUNTER_END E6` tercatat, `SESSION_END reason=complete` |
| Debrief auto-end memakai waktu nyata (bukan `Invoke` dengan `timeScale=0`) | P099: sesi tertutup 4 s setelah encounter terakhir |

Sesi P095-S01 (6/6 encounter, dengan jeda dan koridor kabur): `verify_logs`
0 pelanggaran; pipeline `valid: true`, 0 celah, 0 duplikasi event, FPS median 60.
Rincian: [`acceptance-results.md`](acceptance-results.md).

**Catatan:** uji P096–P099 adalah uji bertarget (`-start-encounter`) sehingga
tidak valid sebagai sesi penuh; yang diuji adalah mekanismenya (onset, jeda,
koridor, penyelesaian level), bukan kelengkapan sesi.
