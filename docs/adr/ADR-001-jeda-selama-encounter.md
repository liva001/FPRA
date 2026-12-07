# ADR-001 — Jeda dinonaktifkan selama encounter aktif

> **Status: DIGANTIKAN oleh ADR-002** (2026-12-07). Pemilik proyek memutuskan peserta
> **boleh** menjeda dan jeda harus diukur sebagai perilaku (lihat
> `ADR-002-jeda-diukur.md`). Dokumen ini disimpan sebagai catatan riwayat keputusan.


**Tanggal** 2026-12-07 · **Status** Diusulkan (menunggu keputusan pemilik proyek) ·
**Pengusul** Agen C/Q · **Dampak** `Core/PauseMenu.cs`, `docs/qa-report.md`, SOP sesi

## Konteks

Kontrak §4.6 menetapkan sampel 10 Hz hanya ditulis selama encounter, dan
`../pipeline/thresholds.json` menetapkan `max_gap_s = 2.0`. Pipeline menandai sesi
**tidak valid** bila ada celah antar-sampel > 2 s di dalam satu encounter
(`integrity.py`, `_gap_stats`).

Di sisi lain §7.2 butir 3 meminta: "Time.timeScale = 0, kirim PAUSE/RESUME […]
pastikan sampler berhenti menulis selama pause (tidak ada celah palsu)", sedangkan
uji terimanya berbunyi "Pause 10 detik tidak menimbulkan celah > 2 s pada log".

Ketiga hal itu tidak dapat dipenuhi sekaligus:

1. Jika sampler **berhenti** menulis saat jeda, jeda 10 s selalu meninggalkan celah
   ~10 s di dalam encounter → sesi otomatis tidak valid menurut pipeline.
2. Jika sampler **terus** menulis saat `timeScale = 0`, tercatat 10 s "diam" palsu
   yang akan terbaca sebagai freeze oleh `extract.py` (deadzone gerak 0,20 dan
   rotasi 30°/s), yaitu data perilaku yang tidak pernah terjadi.
3. Menutup encounter saat jeda lalu membukanya lagi menghasilkan dua jendela
   encounter dengan `eid` sama, melanggar definisi selesai "ENCOUNTER_START…END
   tepat satu kali" dan membuat `ONSET` ganda.

## Keputusan yang diusulkan

**Jeda hanya tersedia di luar encounter aktif** (dan di luar tutorial, karena
tutorial juga menghasilkan sampel). Saat pemain menekan Esc di dalam encounter,
game menampilkan pesan singkat "jeda tidak tersedia selama encounter" dan tidak
mengubah `timeScale`. Di luar encounter, jeda berjalan seperti biasa dan menulis
`PAUSE`/`RESUME`.

Alasan: pilihan ini satu-satunya yang menjaga integritas data tanpa mengarang
perilaku. Operator tetap dapat menghentikan sesi kapan saja lewat "Akhiri sesi"
(meta `closed`), atau menutup proses (meta `open` + `aborted`).

## Alternatif yang dipertimbangkan

| Alternatif | Konsekuensi |
| --- | --- |
| Sampler berhenti, celah dibiarkan | Setiap jeda > 2 s membatalkan sesi; tidak dapat diterima untuk 85 partisipan. |
| Sampler terus menulis saat jeda | Freeze palsu 10 s; merusak `fz_longest`, `fz_frac`, `hd_*`. |
| Jeda = akhir encounter (outcome `timeout`) + encounter baru saat resume | Melanggar "satu ENCOUNTER_START/END dan satu ONSET per encounter". |
| Jeda menggeser jam telemetri (mengurangi offset `NowMs`) | `meta.duration_s` tidak lagi sama dengan waktu nyata; juga menyentuh kontrak logger milik Agen T. |

## Dampak

- **Pipeline**: tidak ada perubahan kode. `max_gap_s = 2.0` tetap berlaku.
- **Data**: tidak ada sampel atau event baru. Jeda di luar encounter tidak
  menghasilkan sampel, jadi tidak ada celah.
- **Game/SOP**: peserta tidak dapat menjeda di tengah encounter. Operator harus
  menjelaskan ini sebelum sesi; dicatat di `docs/04_sop_sesi.md` (butir baru).
- **Dokumen**: §7.2 butir 3 dan uji terimanya perlu diklarifikasi pada revisi
  dokumen berikutnya.

## Pertanyaan terbuka untuk pemilik proyek

Apakah peserta boleh menjeda di tengah encounter (dengan konsekuensi sesi
ditandai tidak valid), atau jeda tetap dinonaktifkan seperti keputusan di atas?
