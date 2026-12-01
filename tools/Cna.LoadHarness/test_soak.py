"""Opt-in soak CLI checks. Run separately from the existing load-harness gate."""
import contextlib
import io
import json
import os
import pathlib
import tempfile
import unittest
from unittest import mock

import soak


class SoakTests(unittest.TestCase):
    def test_seed_range_and_file(self):
        self.assertEqual(soak.arguments(['--seeds', '3', '--output', 'out'])[1], [100, 101, 102])
        with tempfile.TemporaryDirectory() as tmp:
            path = pathlib.Path(tmp) / 'seeds'
            path.write_text('18446744073709551615\n0\n')
            self.assertEqual(soak.arguments(['--seed-file', str(path), '--output', 'out'])[1], [2**64 - 1, 0])
            path.write_text('100\n0100\n')
            for flags in (['--seed-file', str(path)], ['--first-seed', str(2**64 - 1), '--seeds', '2'],
                          ['--first-seed', '1', '--seed-file', str(path)], ['--parallel', '0']):
                with self.assertRaises(SystemExit), contextlib.redirect_stderr(io.StringIO()):
                    soak.arguments([*flags, '--output', 'out'])

    def test_report_preserves_first_failure_and_missing_worker(self):
        with tempfile.TemporaryDirectory() as tmp:
            output = pathlib.Path(tmp) / 'out'

            def worker(command, **_):
                seed = int(command[3])
                if seed == 100:
                    pathlib.Path(command[-1]).write_text(json.dumps(dict(seed=seed, status='finding', steps=9,
                        firstDeadEnd=9, findings=[dict(step=9, code='no-owner-option', position='cursor')])))
                return mock.Mock(returncode=1)

            with mock.patch.object(soak, 'DLL', pathlib.Path(__file__)), \
                 mock.patch.object(soak, 'binary_hashes', return_value={'Cna.Core.dll': 'digest'}), \
                 mock.patch.object(soak.subprocess, 'check_output', return_value='main-sha'), \
                 mock.patch.object(soak.subprocess, 'run', side_effect=worker), contextlib.redirect_stdout(io.StringIO()):
                self.assertEqual(soak.main(['--seeds', '2', '--output', str(output)]), 1)
            report = json.loads((output / 'report.json').read_text())
            failed, missing = report['seeds']
            self.assertEqual(failed['firstDeadEnd'], 9)
            self.assertIn('--max-steps 10', failed['findings'][0]['repro'])
            self.assertEqual(missing['status'], 'error')
            self.assertIn('no-owner-option', (output / 'report.md').read_text())

    @unittest.skipUnless(os.environ.get('SANDTABLE_SOAK_INTEGRATION') == '1',
                         'requires the built Release harness and loopback listeners')
    def test_real_http_stage_two_and_seed_file_repeat(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = pathlib.Path(tmp)
            seed_file = root / 'seeds.txt'
            seed_file.write_text('2\n')
            results = []
            for name, selector in (('range', ['--first-seed', '2']), ('file', ['--seed-file', str(seed_file)])):
                output = root / name
                self.assertEqual(soak.main([*selector, '--scenario', 'standard', '--until', 'stage2',
                                            '--replay-every', '5', '--output', str(output)]), 0)
                row = json.loads((output / 'seed-2.json').read_text())
                self.assertEqual(row['position'], 'land.position.operation-2.initiative-declaration')
                self.assertEqual(row['findings'], [])
                self.assertGreater(row['offersChecked'], row['steps'])
                self.assertGreater(row['tamperChecks'], 0)
                self.assertGreater(row['replayChecks'], 1)
                results.append(tuple(row[key] for key in ('seed', 'steps', 'offersChecked', 'replayChecks',
                                                           'tamperChecks', 'position')))
            self.assertEqual(*results)


if __name__ == '__main__':
    unittest.main()
