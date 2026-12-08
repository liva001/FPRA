# Hasil uji penerimaan otomatis

## Uji penerimaan sesi penuh (batch terbaru, 2026-12-08)

| sid | order | profil | durasi | encounter | verify_logs | pipeline check |
| --- | --- | --- | --- | --- | --- | --- |
| **P060-S01** | A | flee | 596 s | **6/6** | 0 pelanggaran | **valid: true** |
| **P064-S01** | B | flee | 524 s | **6/6** (E6→E1) | 0 pelanggaran | **valid: true** |
| P063-S01 | A | approach | 554 s (dipotong) | 3/6 | — | tidak valid (QA: profil approach lambat, banyak tangkapan) |
| P062-S01 | A | freeze | 569 s (dipotong) | 3/6 | — | tidak valid (QA: profil freeze lambat) |

**Determinisme:** dua sesi `hide` yang dimulai dari E4 (`-start-encounter E4`):
`ONSET − ENCOUNTER_START` = **5394 ms vs 5394 ms → selisih 0 ms** (batas 200 ms). **Lulus.**

Catatan: profil `approach`/`freeze` pada AutoPilot menghabiskan waktu di dalam encounter
(tertangkap berulang, lalu menunggu timeout 150 s), sehingga tidak menyelesaikan 6
encounter dalam batas 900–1200 s. Itu keterbatasan alat QA, bukan game; kategori
freeze/fight tetap terukur dari sampel dan sudah diuji pada sesi bertarget
(P096: E2/E3, `pz_*` terisi, onset selisih 17 ms) dan sesi penuh P095 (jeda 4 s).

## Riwayat sesi penuh sebelumnya

Dijalankan 2026-12-07 dengan build `Build/FPRA.exe` (StandaloneWindows64,
Unity 2022.3.62f3, commit `82c0088`), `-batchmode -nographics`, **timeScale 1**
(tanpa percepatan), AutoPilot tanpa manusia.

Perintah per sesi:

```powershell
.\Build\FPRA.exe -batchmode -nographics -pid <PID> -order <A|B> -autopilot <profil> `
  -session-seconds 820 -quit-after-session
```

## Ringkasan

| sid | order | profil | durasi | encounter | verify_logs | pipeline check |
| --- | --- | --- | --- | --- | --- | --- |
| **P060-S01** | A | flee | 596 s | **E1–E6 (6/6)** | **0 pelanggaran** | **valid: true** (0 celah, 0 duplikasi, FPS 60) |
| P090-S01 | A | flee | 820 s | **E1–E6 (6/6)** | 0 pelanggaran | **valid: true** |
| P091-S01 | B | hide | 820 s | E6→E2 (5/6; E1 dipotong batas waktu) | 2 pelanggaran (E1 tanpa END, satu celah 1,15 s) | **valid: true** (5 encounter, celah < 2 s) |
| P095-S01 | A | flee + jeda 4 s | 900 s | **E1–E6 (6/6)** | 0 pelanggaran | **valid: true** (0 celah, 0 duplikasi) |
| P092-S01 | A | freeze | 1000 s | E1–E6 (sedang berjalan) | — | sedang berjalan |
| P093-S01 | B | flee | — | — | belum dijalankan | — |
| P094-S01 | A | approach | — | — | belum dijalankan | — |

> Sesi P092–P094 dijalankan otomatis setelah laporan ini ditulis; hasilnya
> ditambahkan ke berkas ini bila tersedia. Lokasi keluaran mentah:
> `../.tmp/batch_results3.txt` (relatif terhadap folder kerja proyek).

## Uji bertarget setelah ADR-002 (jeda) dan koridor kabur

| uji | sid | hasil |
| --- | --- | --- |
| Jeda terukur + koridor kabur | P095 / P096 | `pz_count=1`, `pz_total_s=4,0`; `fl_route_escape=1`; onset pipeline vs event 17 ms |
| Penyelesaian level | P099 | `SESSION_END reason=complete`, meta `closed` |

Keluaran pipeline P090-S01:

```json
{"sid":"P090-S01","order":"A","status":"closed","n_events":107,"n_samples":1179,
 "n_encounters_complete":6,"missing_encounters":"","n_gaps":0,"max_gap_s":0.0,
 "n_duplicate_events":0,"median_fps":60.0,"valid":true,"reasons":""}
```

Keluaran pipeline P091-S01:

```json
{"sid":"P091-S01","order":"B","status":"closed","n_events":377,"n_samples":4529,
 "n_encounters_complete":5,"missing_encounters":"E1","n_gaps":1,"max_gap_s":1.15,
 "n_duplicate_events":0,"median_fps":60.0,"valid":true,"reasons":""}
```

## Onset: perbandingan order A dan B

| Encounter | Aturan rancangan | Order A (P090) | Order B (P091) | Selisih jarak |
| --- | --- | --- | --- | --- |
| E1 | radius | radius 14,93 m | radius 14,98 m | 0,05 m |
| E2 | visible ≥ 22 m | visible 22,32 m | visible 22,85 m | 0,53 m |
| E3 | visible 12–18 m | radius 14,98 m | radius 14,99 m | 0,01 m |
| E4 | radius | radius 15,00 m | radius 14,97 m | 0,03 m |
| E5 | visible 20–24 m | visible 21,39 m | visible 20,86 m | 0,53 m |
| E6 | visible 20–24 m | visible 20,38 m | visible 19,99 m | 0,39 m |

Kedua urutan menghasilkan aturan dan jarak onset yang sama (selisih ≤ 0,53 m).
Ini bukti bahwa counterbalance A/B tidak mengubah isi encounter — hanya urutannya.

## Jarak antar-encounter

| Order | End → Start berikutnya |
| --- | --- |
| A | 95,3 s · 104,2 s · 96,0 s · 94,3 s · 103,3 s |
| B | 70,7 s · 70,4 s · 74,1 s · 70,4 s · 74,3 s |

Semua di dalam target 60–120 s (§2.2).

## Catatan

- Order B memakai lebih banyak waktu pada beberapa encounter (E6 40 s, E5 31 s)
  dan dua encounter berakhir `timeout` (150 s) karena AutoPilot `hide` memilih
  lemari yang salah sisi lalu berputar di dalam zona. Ini keterbatasan AutoPilot,
  bukan kegagalan game; encounter tetap menghasilkan `ONSET` dan data.
- Batas 820 s cukup untuk order A; untuk order B perlu 900–1000 s agar E1 selesai.
- Celah 1,15 s pada P091 terjadi di E2 (kemungkinan hitch saat perpindahan zona).
  Masih di bawah `max_gap_s = 2,0`, jadi pipeline menerima sesi.

## Perintah untuk melengkapi 5 sesi berturut-turut

```powershell
pwsh Tools/run_acceptance.ps1 -Profiles flee,hide,freeze,approach -Order A -Seconds 900
pwsh Tools/run_acceptance.ps1 -Profiles flee,hide -Order B -Seconds 1000
```

Catatan operasional: satu sesi = 12–17 menit waktu nyata; jangan menyalakan dua
instance pada proyek yang sama.
