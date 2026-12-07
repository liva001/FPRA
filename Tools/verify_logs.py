#!/usr/bin/env python3
"""Validator mandiri untuk berkas sesi telemetri FPRA (Agen T, gate G0).

Memeriksa satu folder sesi (atau folder Logs berisi banyak sesi) tanpa
mengimpor pipeline, supaya bisa dipakai di mesin lab yang hanya punya Python.

Pemeriksaan (sesuai PROMPT §7.1 butir 4):
  (a) ketiga berkas ada dan bisa di-parse
  (b) semua event termasuk 25 tipe sah
  (c) `seq` tanpa lompatan
  (d) `t_ms` monotonik
  (e) field sampel lengkap dengan tipe benar
  (f) jarak antar-sampel 100 ± 40 ms di dalam encounter
  (g) ada ENCOUNTER_START/END untuk E1–E6
  (h) ada ONSET per encounter (tepat satu)

Pemakaian:
    python Tools/verify_logs.py <folder> [--session P001-S01] [--json]
Keluar dengan kode 0 bila tidak ada pelanggaran, 1 bila ada.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any

# ---------------------------------------------------------------------------
# Kontrak (cermin dari implementation/pipeline/schema.py — jangan ditambah)
# ---------------------------------------------------------------------------
EVENT_TYPES = {
    "SESSION_START", "SESSION_END", "PAUSE", "RESUME",
    "TUTORIAL_START", "TUTORIAL_STEP", "TUTORIAL_END",
    "ENCOUNTER_START", "ENCOUNTER_END",
    "THREAT_ACTIVE", "THREAT_VISIBLE_BEGIN", "THREAT_VISIBLE_END", "THREAT_STATE",
    "ONSET",
    "HIDE_ENTER", "HIDE_EXIT",
    "ITEM_PICKUP", "ITEM_USE",
    "ATTACK", "PLAYER_HIT", "PLAYER_CAUGHT",
    "ROUTE_CHOICE", "SCARE", "CHECKPOINT", "RESPAWN",
}

SAMPLE_FIELDS = [
    "t_ms", "eid", "x", "y", "z", "yaw", "pitch", "move", "rot",
    "thr_id", "thr_dist", "thr_vis", "thr_state", "hiding", "fps",
]

ANALYSIS_ENCOUNTERS = ["E1", "E2", "E3", "E4", "E5", "E6"]
KNOWN_EIDS = set(ANALYSIS_ENCOUNTERS) | {"TUT"}

# payload wajib per tipe event: nama -> {kunci: tipe python}
PAYLOAD_TYPES: dict[str, dict[str, type | tuple[type, ...]]] = {
    "SESSION_END": {"reason": str},
    "TUTORIAL_STEP": {"step": int, "t_step_ms": (int, float)},
    "TUTORIAL_END": {"dur_s": (int, float)},
    "ENCOUNTER_END": {"outcome": str, "dur_s": (int, float)},
    "THREAT_ACTIVE": {"threat_id": str, "state": str},
    "THREAT_VISIBLE_BEGIN": {"threat_id": str, "dist_m": (int, float)},
    "THREAT_VISIBLE_END": {"threat_id": str},
    "THREAT_STATE": {"threat_id": str, "state": str},
    "ONSET": {"rule": str, "dist_m": (int, float)},
    "HIDE_ENTER": {"spot_id": str},
    "HIDE_EXIT": {"spot_id": str, "dur_s": (int, float)},
    "ITEM_PICKUP": {"item_id": str, "charges": int},
    "ITEM_USE": {"item_id": str, "charges_left": int},
    "ATTACK": {"threat_id": str, "hit": bool},
    "PLAYER_HIT": {"threat_id": str},
    "PLAYER_CAUGHT": {"threat_id": str},
    "ROUTE_CHOICE": {"portal_id": str, "kind": str},
    "SCARE": {"kind": str},
}

META_REQUIRED = [
    "sid", "pid", "status", "order", "session_index", "game_version", "build_hash",
    "unity_version", "started_utc", "monitor", "fps_cap", "mouse_sensitivity",
    "invert_y", "language", "tutorial_completed", "encounters_completed",
    "aborted", "abort_reason", "operator", "notes",
]

SAMPLE_NUMBERS = ["x", "y", "z", "yaw", "pitch", "move", "rot", "fps"]
SAMPLE_INTS = ["thr_vis", "hiding"]
SAMPLE_STRINGS = ["thr_id", "thr_state"]


class Report:
    def __init__(self, sid: str) -> None:
        self.sid = sid
        self.violations: list[str] = []
        self.warnings: list[str] = []
        self.n_events = 0
        self.n_samples = 0
        self.stats: dict[str, Any] = {}

    def bad(self, message: str) -> None:
        self.violations.append(message)

    def warn(self, message: str) -> None:
        self.warnings.append(message)

    @property
    def ok(self) -> bool:
        return not self.violations


# ---------------------------------------------------------------------------
def read_jsonl(path: Path) -> tuple[list[dict[str, Any]], int]:
    rows: list[dict[str, Any]] = []
    broken = 0
    with open(path, "r", encoding="utf-8", errors="replace") as handle:
        for line in handle:
            line = line.strip()
            if not line:
                continue
            try:
                obj = json.loads(line)
            except json.JSONDecodeError:
                broken += 1
                continue
            if isinstance(obj, dict):
                rows.append(obj)
            else:
                broken += 1
    return rows, broken


def is_number(value: Any) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool)


def check_meta(report: Report, path: Path) -> dict[str, Any]:
    if not path.exists():
        report.bad("meta.json tidak ada")
        return {}
    try:
        meta = json.loads(path.read_text(encoding="utf-8"))
    except json.JSONDecodeError as exc:
        report.bad(f"meta.json tidak bisa di-parse: {exc}")
        return {}
    for key in META_REQUIRED:
        if key not in meta:
            report.bad(f"meta.json: field wajib hilang: {key}")
    if meta.get("status") not in {"open", "closed"}:
        report.bad(f"meta.json: status tidak sah: {meta.get('status')!r}")
    if meta.get("order") not in {"A", "B"}:
        report.bad(f"meta.json: order tidak sah: {meta.get('order')!r}")
    if not isinstance(meta.get("encounters_completed"), list):
        report.bad("meta.json: encounters_completed bukan array")
    report.stats["status"] = meta.get("status")
    return meta


def check_events(report: Report, rows: list[dict[str, Any]], broken: int) -> dict[str, Any]:
    if broken:
        report.bad(f"events: {broken} baris tidak bisa di-parse")
    report.n_events = len(rows)
    if not rows:
        report.bad("events kosong")
        return {}

    last_seq = 0
    last_t = -1.0
    onsets: dict[str, list[float]] = {}
    starts: dict[str, float] = {}
    ends: dict[str, float] = {}
    samples_present = set()

    for index, row in enumerate(rows, start=1):
        for key in ("seq", "t_ms", "e", "eid", "d"):
            if key not in row:
                report.bad(f"event #{index}: field hilang: {key}")
                break
        else:
            seq = row["seq"]
            if not isinstance(seq, int) or isinstance(seq, bool):
                report.bad(f"event #{index}: seq bukan int")
            else:
                if seq != last_seq + 1:
                    report.bad(f"event #{index}: seq melompat {last_seq} -> {seq}")
                last_seq = seq

            t_ms = row["t_ms"]
            if not is_number(t_ms):
                report.bad(f"event #{index}: t_ms bukan angka")
            else:
                if t_ms < last_t:
                    report.bad(f"event #{index}: t_ms tidak monotonik ({last_t} -> {t_ms})")
                last_t = t_ms

            eid = row["eid"]
            if eid is not None and eid not in KNOWN_EIDS:
                report.bad(f"event #{index}: eid tidak sah {eid!r}")

            etype = row["e"]
            if etype not in EVENT_TYPES:
                report.bad(f"event #{index}: tipe tidak sah {etype!r}")
                continue

            payload = row["d"]
            if not isinstance(payload, dict):
                report.bad(f"event #{index}: d bukan objek")
                payload = {}

            for key, types in PAYLOAD_TYPES.get(etype, {}).items():
                if key not in payload:
                    report.bad(f"event #{index} {etype}: payload kehilangan '{key}'")
                elif not isinstance(payload[key], types) or isinstance(payload[key], bool) and types is not bool:
                    report.bad(f"event #{index} {etype}: payload '{key}' bertipe salah")

            allowed = set(PAYLOAD_TYPES.get(etype, {}))
            extra = set(payload) - allowed
            if extra:
                report.warn(f"event {etype}: field tambahan di payload {sorted(extra)}")

            if etype == "ONSET":
                onsets.setdefault(str(eid), []).append(float(t_ms))
            elif etype == "ENCOUNTER_START":
                starts[str(eid)] = float(t_ms)
            elif etype == "ENCOUNTER_END":
                ends[str(eid)] = float(t_ms)
            elif etype in {"THREAT_ACTIVE", "THREAT_STATE", "SCARE", "HIDE_ENTER", "HIDE_EXIT"}:
                samples_present.add(str(eid))

    report.stats["onsets"] = {k: len(v) for k, v in onsets.items()}
    report.stats["starts"] = sorted(starts)
    report.stats["ends"] = sorted(ends)

    for eid in ANALYSIS_ENCOUNTERS:
        if eid not in starts:
            report.bad(f"{eid}: ENCOUNTER_START tidak ada")
        if eid not in ends:
            report.bad(f"{eid}: ENCOUNTER_END tidak ada")
        count = len(onsets.get(eid, []))
        if count == 0:
            report.bad(f"{eid}: ONSET tidak ada")
        elif count > 1:
            report.bad(f"{eid}: ONSET muncul {count} kali (harus tepat satu)")

    for eid, t0 in starts.items():
        if eid in ends and ends[eid] < t0:
            report.bad(f"{eid}: ENCOUNTER_END sebelum ENCOUNTER_START")
    return {"starts": starts, "ends": ends}


def check_samples(report: Report, rows: list[dict[str, Any]], broken: int,
                  starts: dict[str, float], ends: dict[str, float]) -> None:
    if broken:
        report.bad(f"samples: {broken} baris tidak bisa di-parse")
    report.n_samples = len(rows)
    if not rows:
        report.bad("samples kosong")
        return

    last_t = -1.0
    by_eid: dict[str, list[float]] = {}
    first_by_eid: dict[str, float] = {}
    last_by_eid: dict[str, float] = {}

    for index, row in enumerate(rows, start=1):
        keys = set(row)
        missing = [f for f in SAMPLE_FIELDS if f not in keys]
        if missing:
            report.bad(f"sampel #{index}: field hilang {missing}")
            continue
        extra = keys - set(SAMPLE_FIELDS)
        if extra:
            report.warn(f"sampel: field tambahan {sorted(extra)}")

        t_ms = row["t_ms"]
        if not isinstance(t_ms, int) or isinstance(t_ms, bool):
            report.bad(f"sampel #{index}: t_ms bukan int")
            continue
        if t_ms < last_t:
            report.bad(f"sampel #{index}: t_ms tidak monotonik ({last_t} -> {t_ms})")
        last_t = t_ms

        eid = row["eid"]
        if eid not in KNOWN_EIDS:
            report.bad(f"sampel #{index}: eid tidak sah {eid!r}")

        for field in SAMPLE_NUMBERS:
            if not is_number(row[field]):
                report.bad(f"sampel #{index}: {field} bukan angka")
        if row["thr_dist"] is not None and not is_number(row["thr_dist"]):
            report.bad(f"sampel #{index}: thr_dist bukan angka/null")
        for field in SAMPLE_INTS:
            if row[field] not in (0, 1):
                report.bad(f"sampel #{index}: {field} harus 0/1")
        for field in SAMPLE_STRINGS:
            value = row[field]
            if value is not None and not isinstance(value, str):
                report.bad(f"sampel #{index}: {field} harus string/null")
        if row["thr_state"] is not None and row["thr_state"] not in {"patrol", "chase", "idle"}:
            report.bad(f"sampel #{index}: thr_state tidak sah {row['thr_state']!r}")
        if is_number(row["yaw"]) and not (0.0 <= float(row["yaw"]) < 360.0):
            report.bad(f"sampel #{index}: yaw di luar [0,360)")
        if is_number(row["pitch"]) and not (-90.0 <= float(row["pitch"]) <= 90.0):
            report.bad(f"sampel #{index}: pitch di luar [-90,90]")
        if is_number(row["move"]) and not (0.0 <= float(row["move"]) <= 1.0001):
            report.bad(f"sampel #{index}: move di luar [0,1]")

        by_eid.setdefault(eid, []).append(float(t_ms))
        first_by_eid.setdefault(eid, float(t_ms))
        last_by_eid[eid] = float(t_ms)

    # (f) jarak antar-sampel + (h) sampel harus di dalam jendela encounter
    worst = 0.0
    for eid, times in by_eid.items():
        gaps = [b - a for a, b in zip(times, times[1:])]
        for gap in gaps:
            worst = max(worst, gap)
            if gap < 60.0 or gap > 140.0:
                report.bad(f"{eid}: jarak sampel {gap:.0f} ms di luar 100±40 ms")
        if eid in {"E1", "E2", "E3", "E4", "E5", "E6"}:
            if eid in starts and first_by_eid[eid] < starts[eid]:
                report.bad(f"{eid}: sampel pertama sebelum ENCOUNTER_START")
            if eid in ends and last_by_eid[eid] > ends[eid]:
                report.bad(f"{eid}: sampel terakhir setelah ENCOUNTER_END")
    report.stats["worst_gap_ms"] = round(worst, 1)
    report.stats["eids_sampled"] = sorted(by_eid)


def verify_session(folder: Path, sid: str, stamp: str) -> Report:
    report = Report(sid)
    files = {
        "events": folder / f"{sid}_events_{stamp}.jsonl",
        "samples": folder / f"{sid}_samples_{stamp}.jsonl",
        "meta": folder / f"{sid}_meta_{stamp}.json",
    }
    for kind, path in files.items():
        if not path.exists():
            report.bad(f"{kind}: berkas tidak ada ({path.name})")
    if report.violations:
        return report

    events, ev_broken = read_jsonl(files["events"])
    samples, sm_broken = read_jsonl(files["samples"])
    meta = check_meta(report, files["meta"])
    window = check_events(report, events, ev_broken)
    check_samples(report, samples, sm_broken, window.get("starts", {}), window.get("ends", {}))

    if meta:
        completed = meta.get("encounters_completed") or []
        missing = [e for e in ANALYSIS_ENCOUNTERS if e not in completed]
        if missing:
            report.warn(f"meta: encounter belum lengkap: {missing}")
        if meta.get("sid") != sid:
            report.bad(f"meta: sid {meta.get('sid')!r} tidak sama dengan nama berkas {sid!r}")
        if meta.get("pid") != sid.split("-")[0]:
            report.bad("meta: pid tidak cocok dengan sid")
    return report


def discover(folder: Path) -> list[tuple[str, str]]:
    sessions: set[tuple[str, str]] = set()
    for path in folder.glob("*_events_*.jsonl"):
        stem = path.name.split("_events_")[0]
        stamp = path.name.split("_events_")[1].removesuffix(".jsonl")
        sessions.add((stem, stamp))
    return sorted(sessions, key=lambda item: (item[0], item[1]))


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="Validator log sesi FPRA")
    parser.add_argument("folder", help="folder Logs berisi berkas sesi")
    parser.add_argument("--session", default=None, help="hanya periksa satu sid, mis. P001-S01")
    parser.add_argument("--json", action="store_true", help="keluarkan ringkasan JSON")
    args = parser.parse_args(argv)

    folder = Path(args.folder)
    if not folder.exists():
        print(f"folder tidak ditemukan: {folder}", file=sys.stderr)
        return 2

    targets = discover(folder)
    if args.session:
        targets = [t for t in targets if t[0] == args.session]
    if not targets:
        print(f"tidak ada sesi di {folder}", file=sys.stderr)
        return 2

    reports = [verify_session(folder, sid, stamp) for sid, stamp in targets]
    total_bad = sum(len(r.violations) for r in reports)

    if args.json:
        payload = [
            {
                "sid": r.sid,
                "ok": r.ok,
                "n_events": r.n_events,
                "n_samples": r.n_samples,
                "violations": r.violations,
                "warnings": r.warnings,
                "stats": r.stats,
            }
            for r in reports
        ]
        print(json.dumps(payload, indent=2, ensure_ascii=False))
    else:
        for report in reports:
            status = "OK" if report.ok else f"GAGAL ({len(report.violations)} pelanggaran)"
            print(f"\n== {report.sid} ==")
            print(f"   events={report.n_events}  samples={report.n_samples}  "
                  f"worst_gap_ms={report.stats.get('worst_gap_ms', '-')}  "
                  f"status_meta={report.stats.get('status', '-')}")
            print(f"   encounter_start={report.stats.get('starts')}")
            print(f"   onset_per_encounter={report.stats.get('onsets')}")
            print(f"   -> {status}")
            for message in report.violations[:40]:
                print(f"      ! {message}")
            if len(report.violations) > 40:
                print(f"      ... {len(report.violations) - 40} pelanggaran lain")
            for message in report.warnings[:10]:
                print(f"      ~ {message}")

        print(f"\nRingkasan: {len(reports)} sesi, "
              f"{sum(1 for r in reports if r.ok)} lulus, {total_bad} pelanggaran total")
    return 0 if total_bad == 0 else 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
