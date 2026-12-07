# CHANGELOG — FPRA (instrumen FFHF × Big Five)

Format: versi, tanggal, perubahan, alasan. Satu baris per butir.

## v1.0.0-rc — 2026-12-07

**Kerangka & telemetri**
- Menyalin 8 skrip telemetri dari `implementation/game/Telemetry/` ke
  `Assets/_Project/Scripts/Telemetry/` tanpa mengubah kontrak; menambah
  `TelemetrySettings` (ScriptableObject) sebagai satu-satunya sumber ambang §4.7.
- Menambah `SessionFlow` yang mengaktifkan logger setelah identitas partisipan
  diisi (tidak ada log dengan pid salah), menulis meta §4.4 lengkap
  (`tutorial_completed`, `aborted`, `abort_reason`, `notes`), dan menandai
  Alt+F4 sebagai `status: open` + `aborted: true`.
- `PauseMenu`, `IdentityScreen`, `MenuUI`, `HudUI`, `DebriefUI`, `TutorialController`.
- `MetaWriter` (meta lengkap, CultureInfo.InvariantCulture).

**Pemain**
- `PlayerMotor` (2,8/4,2 m/s, Rigidbody + kapsul, friksi nol), `PlayerLook`
  (sensitivitas dari Pengaturan, pitch ±89°), `Interaction` (raycast 2,5 m),
  `CarryingItem` (2 muatan per sesi, serangan tanpa item berbiaya).

**Ancaman**
- `PatrolAgent` (waypoint tetap), `ChaseAgent` (3,4 m/s, berhenti bila pemain
  bersembunyi, tidak menembus dinding), `CatchResolver` (1,2 m selama 0,6 s →
  `PLAYER_CAUGHT`, layar hitam, `RESPAWN`; tidak ada objek di-Destroy).

**Encounter & level**
- `EncounterZone`, `ScareTrigger`, `LevelFlow`, `LevelFinishTrigger`,
  `DoorInteractable`, `NoteReadable`.
- Generator level greybox `Editor/LevelGenerator.cs`: enam encounter berbentuk
  salib (simetris 180° sehingga order A dan B memakai encounter yang sama),
  lemari simetris, portal escape/approach/dark/lit, item di E3/E5/E6, ruang gelap
  E5 berisi catatan, satu `SCARE` per encounter pada offset tetap.
- Tiga adegan baru (`00_Boot`, `01_Menu`, `02_Tutorial`) dan `10_Level01`.

**QA**
- `AutoPilot` empat profil (flee/hide/freeze/approach) dengan gerbang ONSET.
- `LogSelfCheck` (ringkasan ke `notes` meta), `OverlayDebug` (F1).
- `Tools/verify_logs.py` (validator skema mandiri), `Tools/validate_session.py`,
  `Tools/run_acceptance.ps1`, `Tools/import_session.ps1`, `Editor/AutoRun.cs`,
  `Editor/LevelAudit.cs`.

**Alasan**
- Memenuhi gate G0–G3 pada dokumen orkestrasi: log harus terbaca pipeline sebelum
  konten/aset seni dikerjakan.

## Catatan versi berikutnya

- G4 (build beku `v1.0.0-locked`, tag git, hash ambang) menunggu pilot.
- `fl_route_escape` belum dapat bernilai 1 karena `RoutePortal` melaporkan sekali
  per encounter per portal dan portal escape dilewati saat masuk; lihat
  `docs/qa-report.md` butir "fitur yang tidak diskriminatif".
