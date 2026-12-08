# FPRA — instrumen game horor untuk pemodelan FFHF × Big Five

Implementasi `PROMPT_UNITY_GAME_MULTIAGEN.md` (7 peran: T, C, P, D, L, Q, I) di
proyek Unity ini. **Game adalah instrumen ukur**, bukan produk: prioritasnya
adalah log yang valid, bukan hiburan.

- Unity **2022.3.62f3** (LTS), Windows Standalone x64, Built-in RP, Linear, 1920×1080
- Tanpa paket pihak ketiga, tanpa aset berbayar, tanpa audio eksternal (bunyi dibuat
  prosedural saat runtime)
- Data ditulis ke `%USERPROFILE%\AppData\LocalLow\FFHF Research\FPRA\Logs\`

## 1. Alur sesi

```
00_Boot (identitas P001–P099 + kondisi A/B)
    └── 01_Menu (mulai, sensitivitas, keluar)
          └── 02_Tutorial (4 langkah tanpa ancaman)
                └── 10_Level01 (E1 … E6) → debrief → SESSION_END + meta closed
```

Kondisi **A** = E1→E6, kondisi **B** = E6→E1. Encounter-nya identik (bentuk salib
yang simetris 180°), hanya urutan kunjungan yang dibalik.

## 2. Cara membangun & menjalankan

```powershell
# bangun ulang tag/layer, material, prefab, dan empat adegan (deterministik)
Unity.exe -batchmode -quit -projectPath <proyek> `
  -executeMethod FfhfGame.EditorTools.ProjectBuilder.BuildFromCommandLine

# build player Windows -> Build/FPRA.exe
Unity.exe -batchmode -quit -projectPath <proyek> `
  -executeMethod FfhfGame.EditorTools.ProjectBuilder.BuildWindows

# main normal (operator mengisi identitas di layar)
.\Build\FPRA.exe

# sesi otomatis untuk QA (tanpa manusia)
.\Build\FPRA.exe -batchmode -nographics -pid P090 -order A -autopilot flee `
  -session-seconds 820 -quit-after-session
```

Profil AutoPilot: `flee`, `hide`, `freeze`, `approach`.
Argumen lain: `-autopilot-encounters E4`, `-skip-tutorial`, `-build-hash <7 char>`.

## 3. Cara memvalidasi

```powershell
# satu sesi
python Tools\verify_logs.py "$env:USERPROFILE\AppData\LocalLow\FFHF Research\FPRA\Logs" --session P090-S01
powershell -File Tools\import_session.ps1 -SessionId P090-S01 -RunCheck

# uji penerimaan: 5 sesi penuh + determinisme (otomatis, +-2 jam)
powershell -File Tools\run_acceptance.ps1

# setelah pilot: kunci ambang + hash + tag v1.0.0-locked
powershell -File Tools\lock_thresholds.ps1 -Yes -Note "setelah pilot n=10"
```

`verify_logs.py` memeriksa skema (25 event, 15 field sampel, `seq`, `t_ms`, jarak
sampel, kelengkapan E1–E6, satu ONSET per encounter). Pipeline analisis memeriksa
integritas sesi (`python ../implementation/pipeline/run_all.py check --session <sid>`).
Urutan pilot sampai data utama ada di [`docs/pilot-runbook.md`](docs/pilot-runbook.md).

## 4. Peta berkas

```
Assets/_Project/
  Scripts/Telemetry/   logger, sampler, event facade, ambang (TelemetrySettings)
  Scripts/Core/        SessionFlow, SessionConfig, GameManager, PauseMenu, TutorialController
  Scripts/UI/          UiKit, IdentityScreen, MenuUI, HudUI, DebriefUI
  Scripts/Player/      PlayerMotor, PlayerLook, Interaction, CarryingItem
  Scripts/Threat/      PatrolAgent, ChaseAgent, CatchResolver
  Scripts/Encounters/  EncounterZone, ScareTrigger, LevelFlow, LevelFinishTrigger, …
  Scripts/Debug/       AutoPilot, LogSelfCheck, OverlayDebug
  Editor/              ProjectBuilder (generator aset), LevelGenerator, LevelAudit, AutoRun
  Scenes/              00_Boot, 01_Menu, 02_Tutorial, 10_Level01
  Prefabs/             Telemetry, Player, Threat_E1–E6, Encounter_E1–E6
  Settings/Resources/  TelemetrySettings.asset (satu sumber ambang §4.7)
Tools/                 verify_logs.py, validate_session.py, run_acceptance.ps1, import_session.ps1
docs/                  telemetry-contract.md, qa-report.md, level-audit.md, CHANGELOG.md,
                       handoff/01-T … 07-I, adr/ADR-001
```

## 5. Keputusan yang perlu diketahui penguji

1. **Jeda (Esc) diizinkan di mana saja, termasuk di dalam encounter** (ADR-002).
   Simulasi berhenti tetapi jam telemetri tetap berjalan; lama jeda tercatat sebagai
   `PAUSE`/`RESUME` + fitur `pz_count`, `pz_total_s`, `pz_frac`, dan dihitung sebagai
   **flight** (penghindaran) — bukan freeze. Jendela analisis 10 s dihitung dalam
   waktu aktif, jadi jeda tidak menghabiskan jendela.
2. **Koridor kabur**: setiap encounter punya cabang yang hanya dimasuki pemain yang
   melarikan diri, dengan portal `escape` di mulutnya. `fl_route_escape` kini
   terukur (sebelumnya selalu 0).
3. **Aturan onset bergantung pada arah pandang pemain** (kontrak §4.5: onset =
   min(terlihat, radius)). Jarak onset sesuai rancangan, tetapi `rule` bisa
   `radius` pada encounter yang dirancang `visible` bila pemain tidak menoleh.
4. **`-timescale > 1` tidak dipakai untuk QA**: pada Unity 2022.3 batch mode fisika
   Rigidbody tidak mengintegrasikan kecepatan seperti seharusnya saat `timeScale = 4`.
   Uji penerimaan memakai waktu nyata (satu sesi ± 11–14 menit).
5. `build_hash` di `meta.json` bernilai `dev` kecuali diisi `-build-hash`; build
   pilot harus dijalankan dengan hash commit (tag `v1.1.0-rc`, commit `4dc86a0`).

## 6. Status gate

| Gate | Status |
| --- | --- |
| G0 kontrak beku | lulus — 3 berkas terbentuk, `verify_logs` 0 pelanggaran |
| G1 vertical slice E1 | lulus — E1 lengkap dengan ONSET radius, hide, catch, respawn |
| G2 enam encounter | lulus — E1–E6 berurutan dan terbalik (dua sesi `valid: true`) |
| G3 pilot-ready | **sebagian** — AutoPilot & validator siap; 5 sesi berturut-turut dan uji keseimbangan 120 sesi belum semua dijalankan |
| G4 build beku | belum — tersedia `v1.1.0-rc` (tag `v1.1.0-rc`, commit `4dc86a0`) |

Rincian angka ada di [`docs/qa-report.md`](docs/qa-report.md) dan
[`docs/acceptance-results.md`](docs/acceptance-results.md).

## 7. Panduan lengkap pengumpulan & pengolahan data

Mulai dari uji penerimaan mesin, pilot 10 orang, penguncian ambang, pengumpulan
85 sesi, sampai tabel RM1–RM4: [`docs/panduan-pengumpulan-dan-pengolahan-data.md`](docs/panduan-pengumpulan-dan-pengolahan-data.md).
Ringkasan urutan pilot ada di [`docs/pilot-runbook.md`](docs/pilot-runbook.md).
