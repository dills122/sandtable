#!/usr/bin/env python3
"""Measure the prebuilt local Host and verify the connected demo across a process restart."""
import json
import os
from pathlib import Path
import re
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
def launch(save, log):
    start = time.monotonic()
    with log.open("wb") as output:
        host = subprocess.Popen(
            [ROOT / "scripts/play.sh"], stdout=output, stderr=subprocess.STDOUT,
            env={**os.environ, "SANDTABLE_LOCAL_PLAY_DATA": str(save)},
        )
        try:
            while time.monotonic() - start < 90 and host.poll() is None:
                match = re.search(rb"^Open (http://127\.0\.0\.1:\d+)/hot-seat$", log.read_bytes(), re.M)
                if match:
                    address = match[1].decode()
                    with HTTP.open(address + "/hot-seat", timeout=5) as page:
                        assert b"<mr-root" in page.read()
                    break
                time.sleep(0.05)
            else:
                raise RuntimeError("Local Host did not serve Maproom within 90 seconds.")
            print(f"Ready in {time.monotonic() - start:.2f}s, RSS {rss(host)} KiB", flush=True)
            yield address, host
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


def verify(address, save):
    request = Request(address + "/api/v2/campaigns/technical-preview/verification", headers={
        "X-Sandtable-Operator": (save / "operator.key").read_text(), "Sec-Fetch-Site": "same-origin",
    })
    with HTTP.open(request, timeout=30) as response:
        result = json.load(response)
    assert result["isVerified"] and result["gameTurn"] == 2
    return result


def browser_run(address, save, resume=False):
    subprocess.run(["npm", "run", "test:e2e:demo"], cwd=MAPROOM, check=True, env={
        **os.environ, "MAPROOM_DEMO_BASE_URL": address, "MAPROOM_DEMO_RESUME": str(int(resume)),
        "MAPROOM_DEMO_CREDENTIAL_FILE": str(save / "seats.jsonl"),
    })


def main():
    with tempfile.TemporaryDirectory(prefix="sandtable-play-") as tmp:
        save = Path(tmp) / "save"
        with launch(save, Path(tmp) / "first.log") as (address, host):
            for path, mode in [(save, 0o700), (save / "operator.key", 0o600), (save / "seats.jsonl", 0o600)]:
                assert path.stat().st_mode & 0o777 == mode
            for name in ("NOTICE", "LICENSE"):
                with HTTP.open(f"{address}/notices/{name}.txt", timeout=5) as response:
                    assert response.read() == (ROOT / name).read_bytes()
            for name in ("seats.jsonl", "operator.key", "technical-preview.sqlite"):
                try:
                    HTTP.open(f"{address}/{name}", timeout=5).close()
                except HTTPError as error:
                    assert error.code == 404
                else:
                    raise AssertionError("A private save file was served over HTTP.")
            browser_run(address, save)
            before = verify(address, save)
            print(f"Checkpoint RSS {rss(host)} KiB", flush=True)
        print(f"Stopped save {disk(save)} KiB; Host with Maproom {disk(HOST)} KiB", flush=True)
        with launch(save, Path(tmp) / "restart.log") as (address, _):
            assert verify(address, save) == before, "Committed checkpoint changed across restart"
            browser_run(address, save, resume=True)
            assert verify(address, save) == before, "Reopening the checkpoint changed history"
        print(f"Verified restart at {before['positionId']}, {before['eventCount']} events.")


if __name__ == "__main__":
    main()
