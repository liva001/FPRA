# Kontrak Telemetri (salinan beku butir §4)

> Berkas ini adalah salinan butir §4 dokumen PROMPT_UNITY_GAME_MULTIAGEN v1.0,
> tanpa perubahan isi. Bila ada perbedaan antara berkas ini dan `../pipeline/schema.py`,
> kode pipeline yang menang — dan perbedaan itu harus dilaporkan sebagai ADR.
>
> Nilai ambang yang dipakai game ada di `Assets/_Project/Settings/Resources/TelemetrySettings.asset`
> dan identik dengan `../pipeline/thresholds.json` versi 1.0.0.

## 4. KONTRAK BEKU (jangan diubah oleh agen mana pun)

Sumber kebenaran mesin: `../pipeline/schema.py` dan `../pipeline/extract.py`.
Bila dokumen ini berbeda dengan kode pipeline, **kode pipeline yang menang** — dan itu berarti
ada bug di dokumen ini yang harus dilaporkan sebagai ADR.

### 4.1 Struktur folder Unity

```
Assets/
  _Project/
    Scripts/
      Telemetry/        ← milik A1 (T): logger, sampler, event facade, JD
      Core/             ← milik A2 (C): SessionFlow, GameManager, SceneRouter, PauseMenu
      UI/               ← milik A2 (C): layar identitas, HUD minimal, debrief
      Player/           ← milik A3 (P): PlayerMotor, PlayerLook, Interaction, CarryingItem
      Threat/           ← milik A4 (D): PatrolAgent, ChaseAgent, CatchResolver, ThreatWatcher
      Encounters/       ← milik A5 (L): EncounterZone, HideSpot, RoutePortal, DefenseItem, ScareTrigger
      Debug/            ← milik A6 (Q): AutoPilot, LogSelfCheck, OverlayDebug
    Scenes/
      00_Boot.unity             ← C
      01_Menu.unity             ← C
      02_Tutorial.unity         ← C
      10_Level01.unity          ← L   (satu-satunya scene gameplay)
    Prefabs/
      Telemetry.prefab          ← T
      Player.prefab             ← P
      Threat_*.prefab           ← D
      Encounter_*.prefab        ← L
    Settings/
      TelemetrySettings.asset   ← T
Tools/
  validate_session.py           ← Q (pakai pipeline yang sudah ada)
docs/
  telemetry-contract.md         ← T (salinan §4 ini, tanpa modifikasi)
  qa-report.md                  ← Q
  handoff/NN-<agen>.md          ← semua agen
  adr/ADR-XXX.md                ← siapa pun yang mengusulkan perubahan kontrak
```

### 4.2 Tag dan layer (wajib, sekali buat, jangan diganti)

| Nama | Jenis | Dipakai di |
| --- | --- | --- |
| `Player` | Tag | root pemain (semua trigger memakai `CompareTag("Player")`) |
| `Player` | Layer | collider pemain |
| `Threat` | Layer | collider ancaman |
| `Occlusion` | Layer | dinding, pintu, prop besar (untuk uji `Linecast`) |

**Jangan masukkan layer `Threat` ke occlusion mask.** Kalau ancaman dianggap penghalang,
`thr_vis` akan selamanya 0 dan tidak ada onset.

### 4.3 Nama berkas, lokasi, dan format

- Lokasi: `Application.persistentDataPath/Logs/` (di Windows: `%USERPROFILE%\AppData\LocalLow\<Company>\<Product>\Logs`).
- Nama: `<sid>_events_<yyyyMMddTHHmmss>.jsonl`, `<sid>_samples_<yyyyMMddTHHmmss>.jsonl`,
  `<sid>_meta_<yyyyMMddTHHmmss>.json`, dengan **stempel yang sama** untuk ketiga berkas.
- `<sid>` = `<pid>-S01`, `<pid>` = `P001`…`P099` (tanpa nama/NIM).
- JSONL: UTF-8 tanpa BOM, pemisah `\n`, **append-only**, `Flush()` tiap 20 baris atau 0,5 s.
- Semua angka diformat `CultureInfo.InvariantCulture` (desimal titik). Tanpa ini, PC ber-locale
  Indonesia menulis koma dan JSON rusak — kesalahan klasik yang menghabiskan satu hari.

### 4.4 `meta.json` (contoh valid)

```json
{
  "sid": "P007-S01",
  "pid": "P007",
  "status": "closed",
  "order": "A",
  "session_index": 1,
  "game_version": "1.0.0",
  "build_hash": "a1b2c3d",
  "unity_version": "6000.0.23f1",
  "started_utc": "2026-03-12T07:02:33Z",
  "ended_utc": "2026-03-12T07:54:10Z",
  "duration_s": 3097.4,
  "monitor": "1920x1080",
  "fps_cap": 60,
  "mouse_sensitivity": 1.3,
  "invert_y": false,
  "language": "id",
  "tutorial_completed": true,
  "encounters_completed": ["TUT", "E1", "E2", "E3", "E4", "E5", "E6"],
  "aborted": false,
  "abort_reason": null,
  "operator": "OP1",
  "notes": ""
}
```

`status` = `open` saat sesi dimulai, ditimpa `closed` saat keluar normal. Berkas yang masih
`open` dianggap sesi terpotong oleh pipeline — itu perilaku yang benar, jangan "diperbaiki".

### 4.5 Taksonomi event — 25 tipe, nama persis, huruf besar

| `e` | Payload | Kapan |
| --- | --- | --- |
| `SESSION_START` | — | frame pertama setelah logger siap |
| `SESSION_END` | `reason` (`complete`/`quit`/`error`) | keluar normal |
| `PAUSE` / `RESUME` | — | menu jeda dibuka/ditutup |
| `TUTORIAL_START` | — | awal tutorial |
| `TUTORIAL_STEP` | `step` (int), `t_step_ms` (num) | tiap sub-tugas selesai |
| `TUTORIAL_END` | `dur_s` | akhir tutorial |
| `ENCOUNTER_START` | — | pemain masuk zona encounter |
| `ENCOUNTER_END` | `outcome` (`survived`/`caught`/`skipped`/`timeout`), `dur_s` | keluar zona / selesai |
| `THREAT_ACTIVE` | `threat_id`, `state` | ancaman diaktifkan |
| `THREAT_VISIBLE_BEGIN` | `threat_id`, `dist_m` | transisi tidak terlihat → terlihat |
| `THREAT_VISIBLE_END` | `threat_id` | transisi sebaliknya |
| `THREAT_STATE` | `threat_id`, `state` (`patrol`/`chase`/`idle`) | perubahan status |
| `ONSET` | `rule` (`visible`/`radius`), `dist_m` | pertama kali terlihat atau masuk radius 15 m; **sekali per encounter** |
| `HIDE_ENTER` | `spot_id` | masuk tempat sembunyi |
| `HIDE_EXIT` | `spot_id`, `dur_s` | keluar |
| `ITEM_PICKUP` | `item_id`, `charges` | ambil item |
| `ITEM_USE` | `item_id`, `charges_left` | pakai item pertahanan |
| `ATTACK` | `threat_id`, `hit` (bool) | serangan pemain |
| `PLAYER_HIT` | `threat_id` | pemain kena |
| `PLAYER_CAUGHT` | `threat_id` | gagal / tertangkap |
| `ROUTE_CHOICE` | `portal_id`, `kind` (`escape`/`dark`/`lit`/`approach`) | melewati portal bercabang |
| `SCARE` | `kind` (`audio`/`visual`/`event`) | jump scare dipicu |
| `CHECKPOINT` / `RESPAWN` | — | pemulihan posisi |

Bentuk baris: `{"seq":41,"t_ms":52310,"e":"HIDE_ENTER","eid":"E4","d":{"spot_id":"L2"}}`
— `seq` naik 1 tanpa lompatan, `eid` null untuk event tingkat sesi, `t_ms` milidetik sejak
`SESSION_START`.

### 4.6 Sampel 10 Hz — 15 field, nama persis

```json
{"t_ms":52400,"eid":"E4","x":12.31,"y":0.02,"z":-4.77,"yaw":91.4,"pitch":-2.1,
 "move":0.00,"rot":0.0,"thr_id":"T3","thr_dist":21.4,"thr_vis":1,"thr_state":"patrol",
 "hiding":0,"fps":58}
```

| Field | Tipe | Aturan |
| --- | --- | --- |
| `t_ms` | int | milidetik sejak `SESSION_START`, monotonik (`Time.realtimeSinceStartupAsDouble`) |
| `eid` | str | **persis** `E1`…`E6` (boleh `TUT` saat tutorial) |
| `x`, `y`, `z` | float | posisi world pemain |
| `yaw` | float | derajat `[0,360)`, dinormalisasi |
| `pitch` | float | derajat `[-89,89]` |
| `move` | float | magnitudo input gerak `[0,1]` setelah deadzone |
| `rot` | float | laju pandang derajat/detik (dari delta yaw+pitch / dt) |
| `thr_id` | str/null | **null** bila tidak ada ancaman aktif di dunia |
| `thr_dist` | float/null | jarak horizontal pemain–ancaman (meter) |
| `thr_vis` | 0/1 | frustum + `Linecast` bebas halangan (occlusion mask saja) |
| `thr_state` | str/null | `patrol`/`chase`/`idle` |
| `hiding` | 0/1 | pemain di dalam `HideSpot` |
| `fps` | float | FPS rata-rata 1 detik terakhir |

Aturan tambahan:
- Sampel hanya ditulis **selama encounter** (dan tutorial). Di luar encounter: tidak ada baris.
- Sampel pertama suatu `eid` harus setelah `ENCOUNTER_START`; sampel terakhir sebelum `ENCOUNTER_END`.
- Jangan menyusul banyak sampel setelah frame tersendat: maksimum satu sampel per interval.

### 4.7 Ambang (dari `../pipeline/thresholds.json`, jangan ditulis ulang di kode)

| Parameter | Nilai | Konsekuensi desain |
| --- | --- | --- |
| interval sampel | 0,1 s | ambang 1,5 s = 15 sampel |
| `W` (pasca-kontak) | 10 s | jarak kabur harus bisa ditempuh < 10 s |
| `A` (antisipasi) | 10 s | portal rute harus dilewati 2–9 s sebelum onset |
| radius onset | 15 m | spasi ancaman–pemain saat aktivasi > 15 m, kecuali memang ingin onset radius |
| durasi freeze minimum | 1,5 s | ancaman tidak boleh membunuh < 4 s |
| deadzone gerak | 0,20 | nilai `move` di bawah ini = diam |
| deadzone rotasi | 30 °/s | di bawah ini = tidak menoleh |

**Aturan freeze vs hide (penting):** freeze **tidak** dihitung saat `hiding = 1`. Jangan
"memperbaiki" ini di sisi game; aturannya ada di pipeline. Tugas game hanya memastikan
`hiding` akurat.

### 4.8 Larangan teknis

| Dilarang | Ganti dengan |
| --- | --- |
| `Time.time` untuk cap waktu | `Time.realtimeSinceStartupAsDouble` |
| `ToString()` tanpa culture | `ToString("F3", CultureInfo.InvariantCulture)` |
| Menyimpan log di memori lalu menulis di akhir | tulis append + `Flush()` berkala |
| `File.WriteAllText` untuk menambah baris | `StreamWriter` dengan `Append`/`Create` sekali |
| Ambang hard-coded (`1.5f`, `15f`) | baca dari `TelemetrySettings` (satu sumber) |
| Nama event buatan sendiri | hanya 25 tipe di §4.5 |
| Mengubah skema `d` | ajukan ADR |
| `Random` untuk pemicu ancaman | waypoint/waktu tetap |
| `Destroy` objek ancaman saat tertangkap | nonaktifkan + `RESPAWN` |

---
