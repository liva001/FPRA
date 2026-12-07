#!/usr/bin/env python3
"""Validasi satu sesi: skema log + pipeline analisis (Agen Q).

Contoh:
    python Tools/validate_session.py --session P001-S01
    python Tools/validate_session.py --session P001-S01 --logs "C:/Users/.../LocalLow/FFHF Research/FPRA/Logs"

Langkah:
  1. `Tools/verify_logs.py` (skema, seq, t_ms, 25 tipe event, kelengkapan E1–E6)
  2. `implementation/pipeline/run_all.py check --session <sid>` (aturan pipeline:
     jumlah encounter, celah waktu, FPS median, duplikasi event)
Keluar 0 hanya bila keduanya lulus.
"""

from __future__ import annotations

import argparse
import glob
import json
import shutil
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
UNITY_ROOT = HERE.parent
IMPL_ROOT = UNITY_ROOT.parent / "implementation"
PIPELINE = IMPL_ROOT / "pipeline" / "run_all.py"
RAW_DIR = IMPL_ROOT / "data" / "raw"

sys.path.insert(0, str(HERE))
import verify_logs  # noqa: E402


def default_logs_dir() -> Path:
    home = Path.home()
    return home / "AppData" / "LocalLow" / "FFHF Research" / "FPRA" / "Logs"


def find_session_files(folder: Path, sid: str) -> dict[str, Path]:
    files: dict[str, Path] = {}
    for kind in ("events", "samples", "meta"):
        ext = "json" if kind == "meta" else "jsonl"
        matches = sorted(folder.glob(f"{sid}_{kind}_*.{ext}"))
        if matches:
            files[kind] = matches[-1]
    return files


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="Validasi satu sesi FPRA")
    parser.add_argument("--session", required=True, help="sid, mis. P001-S01")
    parser.add_argument("--logs", default=str(default_logs_dir()), help="folder Logs")
    parser.add_argument("--import-to-raw", action="store_true",
                        help="salin 3 berkas ke implementation/data/raw sebelum cek pipeline")
    args = parser.parse_args(argv)

    logs = Path(args.logs)
    sid = args.session
    if not logs.exists():
        print(f"folder log tidak ditemukan: {logs}", file=sys.stderr)
        return 2

    files = find_session_files(logs, sid)
    if len(files) != 3:
        print(f"berkas sesi {sid} tidak lengkap di {logs}: {sorted(files)}", file=sys.stderr)
        return 2

    print(f"== verify_logs: {sid} ==")
    report = verify_logs.verify_session(logs, sid, files["events"].name.split("_events_")[1]
                                        .removesuffix(".jsonl"))
    print(f"   events={report.n_events} samples={report.n_samples} "
          f"status={report.stats.get('status')} onsets={report.stats.get('onsets')}")
    for message in report.violations:
        print(f"   ! {message}")
    for message in report.warnings:
        print(f"   ~ {message}")

    pipeline_ok = True
    if report.ok or args.import_to_raw:
        if args.import_to_raw:
            RAW_DIR.mkdir(parents=True, exist_ok=True)
            for path in files.values():
                shutil.copy2(path, RAW_DIR / path.name)
            print(f"   disalin ke {RAW_DIR}")

        if PIPELINE.exists():
            print(f"== pipeline check: {sid} ==")
            proc = subprocess.run(
                [sys.executable, str(PIPELINE), "check", "--session", sid],
                cwd=str(IMPL_ROOT), capture_output=True, text=True,
            )
            print(proc.stdout.strip())
            if proc.stderr.strip():
                print(proc.stderr.strip(), file=sys.stderr)
            pipeline_ok = proc.returncode == 0
        else:
            print(f"   pipeline tidak ditemukan: {PIPELINE}", file=sys.stderr)
            pipeline_ok = False

    ok = report.ok and pipeline_ok
    print(f"\nHASIL: {'LULUS' if ok else 'GAGAL'}")
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
