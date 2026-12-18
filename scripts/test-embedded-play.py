#!/usr/bin/env python3
"""Measure the prebuilt local Host and verify the connected demo across a process restart."""
import argparse
import json
import os
from pathlib import Path
import re
import shutil
import signal
import subprocess
import tempfile
import time
from contextlib import contextmanager
from urllib.error import HTTPError
from urllib.request import ProxyHandler, Request, build_opener

ROOT = Path(__file__).resolve().parents[1]
MAPROOM = ROOT / "src/Cna.Maproom"
HOST = ROOT / "artifacts/bin/Cna.OrleansHost/release"
HTTP = build_opener(ProxyHandler({}))


def disk(path):
    return int(subprocess.check_output(["du", "-sk", path]).split()[0])


def rss(host):
    return int(subprocess.check_output(["ps", "-o", "rss=", "-p", str(host.pid)]))


@contextmanager
def launch(save, log, launcher, desktop, scenario=None):
    start = time.monotonic()
    with log.open("wb") as output:
        env = {**os.environ, "SANDTABLE_LOCAL_PLAY_DATA": str(save),
               "PATH": str(desktop), "SANDTABLE_TEST_BROWSER": str(log.with_suffix(".browser"))}
        env.pop("SANDTABLE_PREVIEW_BROWSER", None)
        env.pop("SANDTABLE_PREVIEW_SCENARIO", None)
        if scenario:
            env["SANDTABLE_PREVIEW_SCENARIO"] = scenario
        host = subprocess.Popen(
            [launcher], stdout=output, stderr=subprocess.STDOUT, cwd=log.parent,
            env=env,
        )
        try:
            while time.monotonic() - start < 90 and host.poll() is None:
                match = re.search(rb"^Open (http://127\.0\.0\.1:\d+)/hot-seat$", log.read_bytes(), re.M)
                if match:
                    address = match[1].decode()
                    with HTTP.open(address + "/hot-seat", timeout=5) as page:
                        assert b"<mr-root" in page.read()
                    opened = log.with_suffix(".browser")
                    if not opened.exists() or not opened.stat().st_size:
                        time.sleep(0.05)
                        continue
                    assert Path(opened.read_text().strip()) == save / "open-preview.htm"
                    break
                time.sleep(0.05)
            else:
                raise RuntimeError("Local Host did not serve Maproom within 90 seconds.")
            page = save / "open-preview.htm"
            assert page.stat().st_mode & 0o777 == 0o600
            token = re.search(rb"#launch=([a-f0-9]{64})", page.read_bytes())[1].decode()
            reject_bootstrap(address, token, origin="https://unrelated.invalid")
            reject_bootstrap(address, token, site="cross-site")
            reject_bootstrap(address, "0" * 64)
            reject_bootstrap(address, "")
            print(f"Ready in {time.monotonic() - start:.2f}s, RSS {rss(host)} KiB", flush=True)
            yield address, host
            reject_bootstrap(address, token)
            assert token.encode() not in log.read_bytes()
        finally:
            if host.poll() is None:
                host.send_signal(signal.SIGINT)
                try:
                    host.wait(30)
                except subprocess.TimeoutExpired:
                    host.kill()
                    host.wait()
                    raise
            if host.returncode != 0:
                raise RuntimeError(f"Local Host exited with code {host.returncode}.")
        seats = [json.loads(line) for line in (save / "seats.jsonl").read_text().splitlines()]
        secrets = [(save / "operator.key").read_text(), *(seat["secret"] for seat in seats)]
        if any(secret.encode() in log.read_bytes() for secret in secrets):
            raise RuntimeError("A private credential appeared in Host output.")


def reject_bootstrap(address, token, origin=None, site="same-origin"):
    headers = {"Origin": origin or address, "Sec-Fetch-Site": site}
    request = Request(address + "/local-play/start", headers=headers,
                      data=token.encode("ascii"))
    try:
        HTTP.open(request, timeout=5).close()
    except HTTPError as error:
        assert error.code == 404 and error.headers["Cache-Control"] == "no-store"
    else:
        raise AssertionError("Invalid or spent launch ticket was accepted")


def verify(address, save):
    request = Request(address + "/api/v2/campaigns/technical-preview/verification", headers={
        "X-Sandtable-Operator": (save / "operator.key").read_text(), "Sec-Fetch-Site": "same-origin",
    })
    with HTTP.open(request, timeout=30) as response:
        result = json.load(response)
    assert result["isVerified"] and result["gameTurn"] == 2
    return result


def browser_run(address, save, resume=False, wells=False):
    subprocess.run(["npm", "run", "test:e2e:demo"], cwd=MAPROOM, check=True, env={
        **os.environ, "MAPROOM_DEMO_BASE_URL": address, "MAPROOM_DEMO_RESUME": str(int(resume)),
        "MAPROOM_DEMO_WELLS": str(int(wells)),
        "MAPROOM_DEMO_LAUNCH_FILE": str(save / "open-preview.htm") if (save / "open-preview.htm").exists() else "",
        "MAPROOM_DEMO_CREDENTIAL_FILE": str(save / "seats.jsonl"),
    })


def check_unknown_scenario(launcher, desktop, save):
    result = subprocess.run(
        [launcher], cwd=save.parent, capture_output=True, timeout=30,
        env={**os.environ, "PATH": str(desktop), "SANDTABLE_LOCAL_PLAY_DATA": str(save),
             "SANDTABLE_PREVIEW_SCENARIO": "wells-v1"},
    )
    assert result.returncode != 0
    assert b"SANDTABLE_PREVIEW_SCENARIO" in result.stderr
    assert not save.exists()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--launcher", type=Path, help="Check an extracted native bundle")
    launcher = parser.parse_args().launcher
    with tempfile.TemporaryDirectory(prefix="sandtable-play-") as tmp:
        save = Path(tmp) / "save"
        desktop = Path(tmp) / "desktop"
        desktop.mkdir()
        (desktop / "dirname").symlink_to("/usr/bin/dirname")
        for name in ("open", "xdg-open"):
            handler = desktop / name
            handler.write_text('#!/bin/sh\nprintf "%s\\n" "$1" > "$SANDTABLE_TEST_BROWSER"\n')
            handler.chmod(0o700)
        if launcher:
            launcher = launcher.resolve()
            installed = launcher.parent
        else:
            launcher = ROOT / "scripts/play.sh"
            installed = HOST
            for name in ("bash", "dotnet"):
                (desktop / name).symlink_to(shutil.which(name))
        check_unknown_scenario(launcher, desktop, Path(tmp) / "invalid")
        wells = Path(tmp) / "wells"
        with launch(wells, Path(tmp) / "wells.log", launcher, desktop) as (address, _):
            browser_run(address, wells, wells=True)
        with launch(save, Path(tmp) / "first.log", launcher, desktop, "combat-gt1") as (address, host):
            for path, mode in [(save, 0o700), (save / "operator.key", 0o600), (save / "seats.jsonl", 0o600)]:
                assert path.stat().st_mode & 0o777 == mode
            for name in ("NOTICE", "LICENSE"):
                with HTTP.open(f"{address}/notices/{name}.txt", timeout=5) as response:
                    assert response.read() == (ROOT / name).read_bytes()
            for name in ("seats.jsonl", "operator.key", "open-preview.htm", "technical-preview.sqlite"):
                try:
                    HTTP.open(f"{address}/{name}", timeout=5).close()
                except HTTPError as error:
                    assert error.code == 404
                else:
                    raise AssertionError("A private save file was served over HTTP.")
            started = time.monotonic()
            browser_run(address, save)
            print(f"Connected route {time.monotonic() - started:.2f}s", flush=True)
            before = verify(address, save)
            print(f"Checkpoint RSS {rss(host)} KiB", flush=True)
        print(f"Stopped save {disk(save)} KiB; installed {disk(installed)} KiB", flush=True)
        with launch(save, Path(tmp) / "restart.log", launcher, desktop, "combat-gt1") as (address, _):
            assert verify(address, save) == before, "Committed checkpoint changed across restart"
            browser_run(address, save, resume=True)
            assert verify(address, save) == before, "Reopening the checkpoint changed history"
        print(f"Verified restart at {before['positionId']}, {before['eventCount']} events.")


if __name__ == "__main__":
    main()
