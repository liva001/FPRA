# ADR-002 — Jeda diizinkan di mana saja dan diukur sebagai perilaku menghindar

**Tanggal** 2026-12-07 · **Status** Diputuskan pemilik proyek ("peserta boleh menjeda; jeda
penting dalam game horor") · **Menggantikan** ADR-001 (jeda dinonaktifkan) ·
**Dampak** `PauseMenu`, `TelemetrySampler`, `EncounterZone`, `pipeline/extract.py`,
`schema.FEATURE_COLUMNS`, `docs/02_kamus_fitur.md`, `docs/04_sop_sesi.md`

## Konteks

ADR-001 menonaktifkan jeda selama encounter karena sampler berhenti menulis saat
`Time.timeScale = 0`, sehingga jeda > 2 s meninggalkan celah dan membatalkan sesi
(`max_gap_s = 2,0`). Pemilik proyek memutuskan bahwa peserta **harus** boleh menjeda —
alasan etika dan kenyamanan — dan bahwa perilaku menjeda itu sendiri adalah data
(berapa kali, berapa lama, dan kaitannya dengan strategi menghindar).

## Keputusan

1. **Jeda diizinkan di mana saja**, termasuk di tengah encounter.
2. Saat jeda, **simulasi berhenti** (`Time.timeScale = 0`) tetapi **jam telemetri tetap
   berjalan** (`Time.realtimeSinceStartupAsDouble`): `t_ms`, durasi sesi, dan durasi
   encounter memakai waktu nyata, sehingga panjang jeda terukur.
3. `PAUSE`/`RESUME` dicatat **dengan `eid`** encounter yang aktif.
4. Sampler **tetap menulis 10 Hz** (tidak ada celah log) dan menulis `move = 0`,
   `rot = 0` selama jeda.
5. **Jendela analisis (W=10 s dan A=10 s) dihitung dalam waktu AKTIF**, bukan waktu
   nyata: jeda tidak "memakan" jendela. Tanpa aturan ini, peserta yang menjeda tepat
   setelah onset kehilangan seluruh jendela perilakunya — padahal justru itu datanya.
6. **Jeda tidak dihitung sebagai freeze.** Freeze adalah tidak bergerak saat ancaman
   hadir; jeda adalah keluar dari situasi. Sampel selama jeda dikeluarkan dari
   perhitungan freeze, flight, dan antisipasi.
7. Tiga fitur baru per encounter (kolom 24–26): `pz_count`, `pz_total_s`, `pz_frac`.
8. Untuk kategori dominan, **jeda dipetakan ke flight** (penghindaran/escape): skor
   flight = `max(z(fl_rad_vel), z(pz_frac))`. Tidak pernah ke freeze.
9. `EncounterZone` tidak menjadwalkan `SCARE` dan tidak menghitung timeout selama jeda.

## Alternatif yang ditolak

| Alternatif | Konsekuensi |
| --- | --- |
| Jeda dibiarkan menulis zeros tanpa penanda (dihitung freeze) | freeze palsu sebesar durasi jeda; mencampur immobility dengan avoidance |
| Sampler berhenti saat jeda | celah > 2 s → sesi tidak valid |
| Jeda mengakhiri encounter (`outcome timeout`) lalu encounter baru | melanggar "satu START/END dan satu ONSET per encounter" |
| Jendela W memakai waktu nyata (jeda memakan jendela) | peserta yang menjeda setelah onset kehilangan seluruh jendela → data hilang justru pada perilaku yang diminati |

## Dampak

- **Pipeline**: `extract.py` menghitung jendela aktif, memutus rentetan freeze di batas
  jeda, dan menambahkan `pz_*`; `aggregate.py` memasukkan `pz_frac` ke skor flight.
  Skema fitur menjadi **26 kolom** (sebelumnya 23). Dokumen §4 tidak berubah (event dan
  field sampel tetap 25 tipe / 15 field); yang berubah adalah daftar fitur turunan.
- **Data lama**: sesi sebelum ADR ini tidak punya `PAUSE`/`RESUME`; `pz_*` bernilai 0
  untuk semua encounter — tetap kompatibel.
- **Thesis**: jeda dilaporkan sebagai perilaku tersendiri (RM2) dan sebagai indikator
  flight; analisis sensitivitas "tanpa jeda sebagai flight" disediakan oleh `pz_frac`
  yang disimpan terpisah.
- **SOP**: operator tidak menanyakan apa pun selama jeda; jeda dicatat otomatis.

## Verifikasi

- Uji unit `extract` dengan jeda 4 s yang disuntikkan: `pz_count=1`, `pz_total_s=4,0`,
  `pz_frac=0,40`, freeze tidak bertambah.
- Sesi AutoPilot dengan `-autopilot-pauses 4`: `PAUSE`/`RESUME` muncul di log,
  `verify_logs` 0 pelanggaran, sesi tetap `valid: true`, `pz_*` terisi.
