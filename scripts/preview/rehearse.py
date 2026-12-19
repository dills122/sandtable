"""Run the machine-checkable Technical Preview acceptance checks."""
import argparse
import contextlib
import json
import os
from pathlib import Path
import platform
import re
import runpy
import shutil
import signal
import sqlite3
import stat
import subprocess
import sys
import tempfile
from zipfile import ZipFile

import bundle

ROOT = bundle.ROOT
MAPROOM = ROOT / "src/Cna.Maproom"
SETUP = "tp.race-to-the-wells.v2"
DECLARATION = "land.position.operation-2.initiative-declaration"
WEATHER = "land.position.operation-1.weather-determination"
TARGETS = {("Darwin", "arm64"): "osx-arm64", ("Darwin", "x86_64"): "osx-x64",
           ("Linux", "x86_64"): "linux-x64"}


class CheckError(Exception):
    """Only fixed, public diagnostics belong in the summary."""


def require(condition, message):
    if not condition:
        raise CheckError(message)


def output_dir(parent):
    parent = (parent or Path(tempfile.gettempdir())).resolve()
    for directory in (parent, *parent.parents):
        require(directory != ROOT and not (directory / ".git").exists(),
                "Choose an output directory outside Git worktrees")
    parent.mkdir(parents=True, exist_ok=True)
    return Path(tempfile.mkdtemp(prefix="preview-", dir=parent))


def command(log, *args, cwd=ROOT):
    with log.open("w") as stream:
        result = subprocess.run(args, cwd=cwd, stdout=stream, stderr=subprocess.STDOUT)
    require(result.returncode == 0, f"exit {result.returncode}, see {log.name}")


def connected(launcher, work, restart):
    # The existing launch context checks the OS opener, launch file mode, negative
    # origins, spent ticket and Host log secrecy. It owns and reaps the exec'd PID.
    play = runpy.run_path(str(ROOT / "scripts/test-embedded-play.py"))
    desktop = work / "desktop"
    desktop.mkdir()
    for name in ("bash", "dirname", "dotnet"):
        (desktop / name).symlink_to(shutil.which(name))
    for name in ("open", "xdg-open"):
        handler = desktop / name
        handler.write_text('#!/bin/sh\nprintf "%s\\n" "$1" > "$SANDTABLE_TEST_BROWSER"\n')
        handler.chmod(0o700)
    save = work / "Wells save"
    with play["launch"](save, work / "host.log", launcher, desktop) as (address, _):
        with play["HTTP"].open(address + "/health", timeout=10) as response:
            require(response.read() == b"Healthy", "Host unhealthy")
        with play["HTTP"].open(address + "/hot-seat", timeout=10) as response:
            policy = response.headers.get("Content-Security-Policy", "")
            require("connect-src 'self'" in policy.split(";"), "unexpected connect-src")
        journal = (save / "technical-preview.sqlite").as_uri() + "?mode=ro"
        with contextlib.closing(sqlite3.connect(journal, uri=True)) as db:
            rows = db.execute("SELECT setup_id, scenario_id FROM campaigns "
                              "WHERE campaign_id='technical-preview'").fetchall()
            require(rows == [(SETUP, "race-to-the-wells-v2")], "wrong live campaign")

        browser_run(address, save, wells=True)
    if restart:
        # Separate GT1 regression from check 6. Never mix it into the Wells score.
        save = work / "GT1 save"
        with play["launch"](save, work / "gt1.log", launcher, desktop, "combat-gt1") as (address, _):
            browser_run(address, save)
            before = play["verify"](address, save)
        with play["launch"](save, work / "resume.log", launcher, desktop, "combat-gt1") as (address, _):
            require(play["verify"](address, save) == before, "checkpoint changed on restart")
            browser_run(address, save, resume=True)
            require(play["verify"](address, save) == before, "checkpoint changed on reopen")


def browser_run(address, save, wells=False, resume=False):
    # Send only paths to Playwright. Discard its diagnostics and private video.
    env = {**os.environ, "MAPROOM_DEMO_WELLS": str(int(wells)), "MAPROOM_DEMO_RESUME": str(int(resume)),
           "MAPROOM_DEMO_BASE_URL": address, "MAPROOM_DEMO_CHOICE": "last",
           "MAPROOM_DEMO_LAUNCH_FILE": str(save / "open-preview.htm"),
           "MAPROOM_DEMO_CREDENTIAL_FILE": str(save / "seats.jsonl")}
    result = subprocess.run(["node_modules/.bin/playwright", "test", "--config",
                             "playwright.demo.config.ts", "--output", save.parent / "browser"],
                            cwd=MAPROOM, env=env, stdout=subprocess.DEVNULL,
                            stderr=subprocess.DEVNULL, timeout=420)
    require(result.returncode == 0, "connected browser, handoff or same-origin check failed")


def smoke(launcher, output, restart=False):
    with tempfile.TemporaryDirectory(dir=output) as tmp:
        connected(launcher, Path(tmp), restart)


def inspect_endpoints(archive, rid):
    with ZipFile(archive) as package:
        for name in package.namelist():
            if name.endswith((".js", ".css", ".html", ".json")) or name == bundle.launcher(rid):
                data = package.read(name)
                require(not re.search(rb"OTEL_EXPORTER_|APPLICATIONINSIGHTS_|sentry\.io|"
                                      rb"google-analytics\.com|googletagmanager\.com", data, re.I),
                        "telemetry configuration in archive")
                if name.endswith(".js"):
                    # Angular's URL parser sentinel and DOM namespace constants.
                    for literal in (b"fake", b"www.w3.org/2000/svg", b"www.w3.org/1999/xhtml",
                                    b"www.w3.org/1999/xlink", b"www.w3.org/2000/xmlns/",
                                    b"www.w3.org/XML/1998/namespace", b"www.w3.org/1998/Math/MathML"):
                        data = data.replace(b'"http://' + literal + b'"', b'""')
                require(not re.search(rb"(?:https?|wss?)://", data, re.I),
                        "network endpoint in browser assets, Host settings or launcher")


def native_smoke(archive, rid, output):
    with tempfile.TemporaryDirectory(dir=output, prefix="Extracted Preview ") as tmp:
        target = Path(tmp)
        with ZipFile(archive) as package:
            for member in package.infolist():
                Path(package.extract(member, target)).chmod(stat.S_IMODE(member.external_attr >> 16))
        smoke(target / bundle.launcher(rid), output, restart=True)


def result_text(terminal):
    if not isinstance(terminal, dict) or not isinstance(terminal.get("tally"), dict):
        return None
    counts = {k.lower(): v for k, v in terminal["tally"].items()}
    axis, commonwealth = counts.get("axis"), counts.get("commonwealth")
    if any(type(n) is not int or n < 0 for n in (axis, commonwealth)) or axis + commonwealth > 3:
        return None
    winner = "Axis" if axis > commonwealth else "Commonwealth" if commonwealth > axis else "draw"
    if "winner" not in terminal:
        return None
    actual = terminal["winner"]
    if actual is None:
        actual = "draw"
    if not isinstance(actual, str) or actual.lower() != winner.lower():
        return None
    return f"{winner} (Axis {axis}, Commonwealth {commonwealth})"


def seed_status(row):
    findings = row["findings"]
    if not all(type(row.get(key)) is int and row[key] > 0
               for key in ("steps", "offersChecked", "replayChecks", "tamperChecks")):
        return "FAIL", "missing steps, replay or tamper evidence"
    if (row["status"] == "game-end" and row["exitCode"] == 0 and row["turn"] == 3
            and not findings and row["firstDeadEnd"] is None and row["offersRefused"] == 0):
        result = result_text(row["terminal"])
        if result:
            return "PASS", result
    if (row["turn"] == 3 and row["position"] in (WEATHER, DECLARATION) and row["terminal"] is None
            and row["status"] == "finding" and row["exitCode"] == 1
            and row["offersRefused"] == 0 and len(findings) == 1
            and findings[0]["step"] == row["steps"] and findings[0]["position"] == row["position"]
            and findings[0]["code"] == "no-owner-option" and row["firstDeadEnd"] == row["steps"]):
        return "PENDING", "Turn 3 continuation unavailable (no-owner-option)"
    return "FAIL", f"{row['status']} (see soak/report.json)"


def assess(report, count, code, record):
    rows = report["seeds"]
    require([row["seed"] for row in rows] == list(range(100, 100 + count))
            and report["scenario"] == "wells-v2" and report["until"] == "game-end"
            and report["store"] == "sqlite", "missing or unexpected soak seeds/settings")
    statuses = []
    furthest = (0, 0)
    for row in rows:
        status, reason = seed_status(row)
        stage = re.search(r"\.operation-(\d+)\.", row.get("position") or "")
        furthest = max(furthest, (row.get("turn") or 0, int(stage[1]) if stage else 0))
        statuses.append(status)
        record(f"Seed {row['seed']}", status,
               f"Turn {row.get('turn')} {row.get('position')} | steps {row['steps']} "
               f"refusals {row.get('offersRefused')} replays {row.get('replayChecks')} "
               f"tamper {row.get('tamperChecks')} | {reason}")
    for label, key, failure in (("Cold replay", "replayChecks", "cold-replay-mismatch"),
                                ("Tamper → InvalidHistory", "tamperChecks", "tamper-not-invalid-history")):
        ok = all((r.get(key) or 0) > 0 and not any(f["code"] == failure for f in r["findings"])
                 for r in rows)
        record(label, "PASS" if ok else "FAIL", f"{sum(r.get(key) or 0 for r in rows)} checks")
    position = f"Turn {furthest[0]}" + (f" Stage {furthest[1]}" if furthest[1] else "")
    record("Furthest reported", "PASS" if furthest[0] else "FAIL",
           "Turn 3 Stage 3 result" if "PASS" in statuses else position)
    failed = "FAIL" in statuses or code != int("PENDING" in statuses)
    terminal = "FAIL" if failed else "PENDING" if "PENDING" in statuses else "PASS"
    record("Terminal result", terminal, f"{statuses.count('PASS')}/{count} seeds validated")
    complete = statuses[:20].count("PASS")
    record("20-seed acceptance", "FAIL" if failed else "PASS" if complete == 20 else "PENDING",
           f"{complete}/20 terminal" + (" (use --seeds 20)" if count < 20 else ""))
    require(not failed, f"unexpected soak finding or exit {code}")
    return terminal


def soak(output, count, record):
    # Same CLI entry point, in this process so cancellation unwinds the active
    # worker's subprocess.run and TemporaryDirectory before we return.
    run = runpy.run_path(str(ROOT / "tools/Cna.LoadHarness/soak.py"))["main"]
    with tempfile.TemporaryDirectory(dir=output) as tmp:
        private = Path(tmp) / "soak"
        dest = output / "soak"
        dest.mkdir()
        try:
            code = run(["--scenario", "wells-v2", "--store", "sqlite", "--first-seed", "100",
                        "--seeds", str(count), "--parallel", "1", "--until", "game-end",
                        "--replay-every", "10", "--report", "json+md", "--output", str(private)])
        finally:
            # Preserve completed seed reports on interruption, never raw worker logs.
            for path in private.glob("*.json"):
                path.replace(dest / path.name)
        (private / "report.md").replace(dest / "report.md")
        return assess(json.loads((dest / "report.json").read_text()), count, code, record)


def disclosures():
    readme = (ROOT / "README.md").read_text()
    doc = "docs/preview-disclosed-simplifications.md"
    require(f"]({doc})" in readme and (ROOT / doc).stat().st_size, "missing disclosures")
    for text in (readme, (ROOT / "scripts/preview/README-PLAY.txt").read_text()):
        require(re.search(r"Windows.*experimental.*untested", text, re.I), "missing Windows label")


def rehearse(output, rid, seeds):
    rows = []

    def record(name, status, detail=""):
        rows.append((status, name, detail))

    def check(name, action, *args, ready=True):
        if not ready:
            record(name, "PENDING", "prerequisite failed")
            return False
        print(f"Running {name}", flush=True)
        try:
            status = action(*args)
        except Exception as exc:
            record(name, "FAIL", str(exc) if isinstance(exc, CheckError) else type(exc).__name__)
            return False
        record(name, status or "PASS")
        return True

    def build(name, log, *args, **kwargs):
        return check(name, lambda: command(output / log, *args, **kwargs))

    commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    print(f"Reports: {output}", flush=True)
    built = build("Build checkout", "build.log", "scripts/build-play.sh")
    browser = check("Chromium", lambda: command(output / "chromium.log", "npx", "playwright",
                                                "install", "chromium", cwd=MAPROOM), ready=built)
    check("Host health, Wells v2, ticket", smoke, ROOT / "scripts/play.sh", output, ready=browser)
    check("Disclosure and Windows labels", disclosures)
    archive = ROOT / "dist" / f"Sandtable-{rid}.zip"
    packed = build(f"Package {rid}", "package.log", "scripts/package-preview.sh", rid)
    checked = check("Notices, allowlist and SHA-256", command, output / "inspect.log",
                    "scripts/check-preview.sh", "--inspect-only", archive, ready=packed)
    safe = check("Telemetry endpoint scan", inspect_endpoints, archive, rid, ready=checked)
    check("Bundle seats and GT1 restart", native_smoke, archive, rid, output, ready=safe and browser)
    harness = build("Build HTTP harness", "harness.log", "dotnet", "build",
                    "tools/Cna.LoadHarness/Cna.LoadHarness.csproj", "-c", "Release", "-m:1")
    check("HTTP soak (private Hosts)", soak, output, seeds, record, ready=harness)
    record("Human play and offline audit", "PENDING", "see preview-acceptance.md")
    record("Windows", "PENDING", "not covered")
    table = [f"{status:7} | {name:32} | {detail}".rstrip() for status, name, detail in rows]
    summary = "\n".join([f"{commit} {platform.system()} {platform.machine()} {rid} Release {SETUP}",
                         "STATUS  | CHECK                            | DETAILS", *table]) + "\n"
    (output / "summary.txt").write_text(summary)
    print(summary, end="")
    return int(any(status == "FAIL" for status, _, _ in rows))


def main():
    parser = argparse.ArgumentParser(prog="scripts/rehearse-preview.sh", description=__doc__)
    parser.add_argument("--output", type=Path, help="parent for a new private run directory outside Git")
    parser.add_argument("--seeds", type=int, default=3, help="consecutive seeds from 100 (default 3, full 20)")
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()
    if not 1 <= args.seeds <= 10000:
        parser.error("--seeds must be 1..10000")
    rid = TARGETS.get((platform.system(), platform.machine()))
    if args.dry_run:
        print(f"""scripts/build-play.sh and scripts/play.sh: health, {SETUP}, Chromium launch ticket and both seats
scripts/package-preview.sh {rid}: scripts/check-preview.sh --inspect-only, SHA-256, notices, allowlist, telemetry, native launch
tools/Cna.LoadHarness/soak.py: private HTTP Hosts, seeds 100–{99 + args.seeds}, game-end, cold replay and tamper
Final PASS/FAIL/PENDING table. Windows: not covered""")
        return 0
    if not rid or sys.version_info < (3, 11):
        parser.error("Requires macOS arm64/x64 or Linux x64 and Python 3.11+. Windows: not covered")
    try:
        output = output_dir(args.output)
    except (OSError, CheckError) as exc:
        parser.error(str(exc))
    os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT="1", NG_CLI_ANALYTICS="false")
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(143))
    return rehearse(output, rid, args.seeds)


if __name__ == "__main__":
    sys.exit(main())
