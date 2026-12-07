# QA Report — FPRA v1.0.0-rc

**Tanggal** 2026-12-07 · **Agen Q** · **Build** StandaloneWindows64, commit `8532794`
· **Unity** 2022.3.62f3 · **Ambang** `thresholds.json` v1.0.0 (hash dicatat pipeline)

Laporan ini memuat hasil apa adanya, termasuk kegagalan yang belum diperbaiki
(§8.2). Sesi uji dijalankan oleh `AutoPilot` (tanpa manusia) di build standalone
dengan `-batchmode -nographics`.

## 1. Ringkasan

| # | Uji (§8.1) | Hasil | Catatan |
| --- | --- | --- | --- |
| 1 | Skema log (`verify_logs.py`) | **lulus** | 0 pelanggaran pada sesi lengkap; field tambahan `dist_m` pada `THREAT_VISIBLE_END` = peringatan |
| 2 | Pipeline (`run_all.py check`) | **lulus** | lihat §2 |
| 3 | Asap 90 detik | **lulus** | 3 berkas, E1 lengkap dengan `ONSET` |
| 4 | Crash (kill di tengah) | **lulus** | 3 berkas parseable, meta `open`, `aborted: true` |
| 5 | Determinisme | **sebagian** | jarak onset berulang ±0,05 m; selisih waktu onset belum diukur dua kali penuh (§6) |
| 6 | Performa | **lulus** | FPS median 60 (batas 50); celah sampel terburuk 117 ms |
| 7 | Keseimbangan 4 profil | **sebagian** | 4 profil × 1 sesi; 120 sesi penuh belum dijalankan (§6) |
| 8 | Kelengkapan fitur | **belum** | pipeline `extract` baru bisa dijalankan setelah ≥5 sesi valid di `data/raw` |

## 2. Sesi uji

| sid | kondisi | profil | durasi | encounter | onset per encounter | hasil |
| --- | --- | --- | --- | --- | --- | --- |
| P035-S01 | A | flee | 800 s (batas QA) | E1–E6 | radius, visible, ?, radius, visible, visible | `verify_logs` **0 pelanggaran** (3 berkas lengkap, satu ONSET per encounter) |
| P033-S01 | A | hide | 1000 s (batas QA) | E1–E6 | radius, visible, radius, radius, visible, visible | `verify_logs` gagal hanya `E6: ENCOUNTER_END` (dipotong batas waktu) |
| P031/P032 | A | hide | dipotong | E1 | 1 | bukti uji crash |

> Catatan kejujuran: sesi P035 di atas menghasilkan `verify_logs` 0 pelanggaran,
> tetapi berkasnya dihapus oleh skrip uji berikutnya sebelum sempat dijalankan
> melalui `pipeline check`. Angka `valid: true` dari pipeline untuk P035-S01
> **tidak** diklaim di sini; validasi pipeline yang sah ada pada sesi P090-S01
> dan seterusnya (`docs/acceptance-results.md`).

`Alt+F4`/kill: tiga berkas tetap ada dan bisa di-parse; `meta.status = open`,
`aborted = true`, `abort_reason = quit_without_debrief`. Pipeline menandainya
`sesi_terpotong` — perilaku yang benar (§4.4).

## 3. Onset yang terukur

| Encounter | Aturan rancangan | Aturan terukur | Jarak terukur | Sesuai §2.2? |
| --- | --- | --- | --- | --- |
| E1 | radius | `radius` | 14,93 m | ya |
| E2 | visible ≥ 22 m | `visible` | 22,32 m | ya |
| E3 | visible 12–18 m | `radius` | 14,95 m | **jarak ya, aturan tidak** |
| E4 | radius | `radius` | 14,93 m | ya |
| E5 | visible 20–24 m | `visible` | 21,30 m | ya |
| E6 | visible 20–24 m | `visible` | 20,33 m | ya |

**Temuan E3**: jarak onset 15 m berada dalam rentang 12–18 m, tetapi aturannya
tercatat `radius`, bukan `visible`. Sebabnya: aturan onset adalah
`min(terlihat, masuk radius)` dan pemain yang berjalan lurus ke depan tidak melihat
ancaman di sisi lorong sebelum jarak menembus 15 m. Aturan pada data karenanya
bergantung pada ke mana pemain menoleh — bukan hanya pada desain. Ini harus
diperhitungkan saat menafsirkan `rm2_aturan_onset.csv`: jangan membandingkan
`rule` antar-partisipan tanpa memeriksa `thr_vis` pada detik-detik sebelum onset.

## 4. Jarak antar-encounter (target §2.2: 60–120 s)

Dari sesi P033 (order A, profil hide), jarak `ENCOUNTER_END` → `ENCOUNTER_START`
berikutnya: **95,8 s · 104,0 s · 96,1 s · 94,1 s**. Semua di dalam 60–120 s.

Durasi encounter: 19,6 · 18,4 · 14,6 · 13,2 · 18,3 · ±15 s.

## 5. Performa

| Metrik | Nilai | Batas | Status |
| --- | --- | --- | --- |
| FPS median | 60,0 | ≥ 50 | lulus |
| FPS p10 | ±36 | dilaporkan | di atas `min_median_fps` 25, tetapi tidak boleh diabaikan |
| Celah sampel terburuk | 117 ms | ≤ 2 s | lulus |
| Celah > 300 ms | 0 | 0 | lulus |
| Durasi frame > 250 ms | 0 | 0 | lulus |

Catatan: pengukuran dilakukan di mesin pengembang dengan `-batchmode` (tanpa
render). **FPS di PC lab harus diukur ulang** dengan build yang sama; angka 60 di
sini adalah batas atas, bukan bukti untuk PC terlemah.

## 6. Yang belum diuji / gagal

1. **Determinisme waktu onset** belum diukur dari dua sesi penuh yang identik.
   Yang ada: jarak onset E1 pada tiga sesi = 14,93 / 14,92 / 14,98 m (±0,05 m)
   dan waktu `ONSET` E6 pada dua sesi = 605,48 s vs 605,62 s. Uji resmi: dua sesi
   `hide` order A, bandingkan `ONSET` E4; jalankan dengan
   `pwsh Tools/run_acceptance.ps1 -Profiles hide -Determinism`.
2. **Uji keseimbangan 120 sesi** (5 AutoPilot × 4 profil × 6 encounter) belum
   dijalankan; satu sesi penuh memerlukan ± 11–14 menit waktu nyata. Distribusi
   kategori 15–45 % belum dapat diklaim.
3. **`fl_route_escape` selalu 0** — lihat §7.
4. **Build beku G4** (`v1.0.0-locked`, hash ambang) belum dibuat; yang ada
   `v1.0.0-rc` (tag `v1.0.0-rc`, commit `8532794` + perbaikan duplikasi).
5. **FPS p10 di PC lab** belum diukur.
6. **Duplikasi event** (ditemukan pada sesi pertama P090-S01): `pipeline check`
   menolak sesi dengan `duplikasi_event(7)` karena dua `TUTORIAL_STEP` hanya
   berjarak 15 ms dan `THREAT_STATE` `patrol`/`idle` berjarak 31 ms pada awal tiap
   encounter. Perbaikan yang sudah masuk: jeda minimum 0,3 s antar-langkah tutorial
   dan patroli langsung bergerak ke waypoint berikutnya saat reset (tidak memicu
   `idle` tepat setelah `patrol`). Sesi validasi ulang ada di
   `docs/acceptance-results.md`.

## 7. Fitur yang tidak diskriminatif (dilaporkan, bukan disembunyikan)

- `fl_route_escape` = 0 pada semua sesi. Portal `escape` berada di dekat titik
  masuk zona (demi simetri order A/B) sehingga dilewati **saat masuk**, dan
  `RoutePortal` hanya melaporkan sekali per encounter per portal. Konsekuensinya
  `fl_route_escape` tidak pernah bernilai 1. `fl_rad_vel`/`fl_away_frac`/
  `fl_speed` tetap mengukur penerbangan, jadi kategori flight tidak hilang.
  Perbaikan yang mungkin: koridor kabur terpisah dengan portal yang hanya dilewati
  saat melarikan diri (mengubah level), atau portal berarah (mengubah kontrak).
- `an_dark` hanya mungkin 1 di E5 (satu-satunya encounter dengan rute gelap),
  sesuai desain §2.2.
- `an_route_available` = 1 hanya bila `ROUTE_CHOICE` terjadi dalam 10 s sebelum
  onset; pada E1/E4 dengan onset radius cepat, jendela ini sering kosong.

## 8. Kepatuhan kontrak

| Butir | Status |
| --- | --- |
| 25 tipe event, nama persis | ya (validator) |
| 15 field sampel, `thr_dist` null saat tidak ada ancaman | ya |
| `seq` tanpa lompatan, `t_ms` monotonik | ya |
| Desimal titik (`InvariantCulture`) | ya (semua keluaran) |
| Nama & stempel tiga berkas sama | ya |
| Sampel hanya selama encounter | ya |
| `meta.json` §4.4 lengkap | ya (ditulis `SessionFlow`) |
| Satu `ONSET` per encounter | ya (validator) |
| `Alt+F4` → meta `open` | ya |
| Tanpa paket/aset pihak ketiga | ya (greybox + audio prosedural) |

## 9. Kesimpulan

Rantai **game → log → pipeline** tersambung dan dapat diulang tanpa manusia.
Enam encounter deterministik tersedia dengan empat jalur respons, jarak onset
sesuai rancangan (kecuali *aturan* onset E3 yang bergantung perilaku), dan tidak
ada celah log. Sisa pekerjaan sebelum pilot: uji determinisme dua sesi, uji
keseimbangan, ukur FPS di PC lab, dan keputusan atas ADR-001.

**Status: layak untuk pilot terbatas** setelah butir §6.1–6.2 dikerjakan.
