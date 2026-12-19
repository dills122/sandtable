"""Offline rehearsal checks. No SDK or browser required."""
from pathlib import Path
import subprocess
import tempfile
import unittest
from zipfile import ZipFile

import rehearse as r


def terminal(seed=100):
    return dict(seed=seed, steps=280, turn=3, position="end", exitCode=0, status="game-end",
                offersChecked=1600, offersRefused=0, firstDeadEnd=None, findings=[],
                replayChecks=29, tamperChecks=20,
                terminal=dict(winner="Axis", tally=dict(axis=2, commonwealth=1)))


class RehearsalTests(unittest.TestCase):
    def assess(self, rows, code=0):
        checks = {}
        report = dict(seeds=rows, scenario="wells-v2", until="game-end", store="sqlite")
        r.assess(report, len(rows), code, lambda name, status, detail: checks.update({name: (status, detail)}))
        return checks

    def test_full_result_and_short_run(self):
        self.assertEqual(self.assess([terminal()])["20-seed acceptance"][0], "PENDING")
        checks = self.assess([terminal(n) for n in range(100, 120)])
        self.assertEqual(checks["20-seed acceptance"][0], "PASS")
        self.assertIn("Axis 2, Commonwealth 1", checks["Seed 100"][1])
        self.assertIsNone(r.result_text(dict(winner="Axis", tally=dict(axis=1, commonwealth=2))))

    def test_only_known_frontier_is_pending(self):
        finding = dict(code="no-owner-option", step=280, position=r.DECLARATION)
        row = dict(terminal(), status="finding", terminal=None, firstDeadEnd=280, exitCode=1,
                   position=r.DECLARATION, findings=[finding])
        self.assertEqual(self.assess([row], 1)["Seed 100"][0], "PENDING")
        weather = dict(row, position=r.WEATHER, findings=[dict(finding, position=r.WEATHER)])
        checks = self.assess([weather], 1)
        self.assertEqual(checks["Furthest reported"][1], "Turn 3 Stage 1")
        self.assertEqual(checks["Terminal result"][0], "PENDING")
        for change in (dict(turn=2), dict(offersRefused=1), dict(exitCode=-11),
                       dict(findings=[finding, dict(finding, code="cold-replay-mismatch")])):
            with self.subTest(change=change), self.assertRaises(r.CheckError):
                self.assess([dict(row, **change)], 1)

    def test_bad_evidence_fails(self):
        for rows in ([terminal(), terminal()], [dict(terminal(), status="step-limit")],
                     [dict(terminal(), terminal=None)], [dict(terminal(), offersRefused=1)]):
            with self.assertRaises(r.CheckError):
                self.assess(rows)
        for change in (dict(replayChecks=0), dict(tamperChecks=0)):
            with self.assertRaises(r.CheckError):
                self.assess([dict(terminal(), **change)])

    def test_endpoint_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory) / "sample.zip"
            with ZipFile(archive, "w") as package:
                package.writestr("main.js", 'fetch("https://collector.invalid")')
            with self.assertRaises(r.CheckError):
                r.inspect_endpoints(archive, "linux-x64")

    def test_dry_run_and_output_isolation(self):
        command = [r.ROOT / "scripts/rehearse-preview.sh", "--dry-run"]
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "unused"
            plan = subprocess.check_output([*command, "--output", output], text=True)
            self.assertIn("100–102", plan)
            self.assertIn("100–119", subprocess.check_output([*command, "--seeds", "20"], text=True))
            self.assertFalse(output.exists())
            link = Path(directory) / "link"
            link.symlink_to(r.ROOT)
            with self.assertRaises(r.CheckError):
                r.output_dir(link / "reports")
            self.assertNotEqual(r.output_dir(output), r.output_dir(output))
