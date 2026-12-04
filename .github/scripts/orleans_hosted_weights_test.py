"""Hosted Orleans timing collection and ordinary CI preflight regressions."""
import importlib.util
import io
import json
from pathlib import Path
import shutil
import sys
import tempfile
import unittest
from unittest import mock

import orleans_hosted_weights as hosted
import orleans_partition as op
from orleans_partition_test import LISTING, T, xml


class PlanTests(unittest.TestCase):
    def setUp(self):
        self.rows = op.parse_listing(LISTING)
        self.weights = dict.fromkeys(op.inventory(self.rows), 0.0)

    def test_missing_weight_names_each_theory_row(self):
        del self.weights[T + 'A.Theory']
        with self.assertRaises(ValueError) as error:
            op.check_plan(self.rows, self.weights, 7)
        for case in ('(x: 1)', '(x: 2)'):
            self.assertIn(T + 'A.Theory' + case, str(error.exception))

    def test_cap_applies_to_slowest_sum_and_includes_equality(self):
        self.weights[T + 'B.Heavy'] = 750.0
        self.weights[T + 'A.Plain'] = 6.0
        self.assertEqual(op.check_plan(self.rows, self.weights, 1)['shard_seconds'], [756.0])
        self.weights[T + 'A.Plain'] = 6.1
        with self.assertRaisesRegex(ValueError, r'shard 1 predicts 756.10s.*756s.*A.Plain'):
            op.check_plan(self.rows, self.weights, 1)
        self.assertEqual(max(op.check_plan(self.rows, self.weights, 2)['shard_seconds']), 750)
        op.check_plan(self.rows, self.weights, 1, fraction=0.75)

    def test_reports_each_oversized_method_and_its_cases_even_on_separate_shards(self):
        self.weights[T + 'A.Theory'] = 920
        self.weights[T + 'B.Heavy'] = 800
        with self.assertRaises(ValueError) as error:
            op.check_plan(self.rows, self.weights, 9)
        units = str(error.exception).split('Individual methods over budget:', 1)[1]
        for case in ('A.Theory (920.00s)', 'A.Theory(x: 1)', 'A.Theory(x: 2)', 'B.Heavy (800.00s)'):
            self.assertIn(T + case, units)

    def test_invalid_weight_or_fraction_fails(self):
        for value in (-1, True, float('inf'), float('nan'), '0'):
            with self.subTest(value=value), self.assertRaisesRegex(ValueError, 'Invalid Orleans weight'):
                op.check_plan(self.rows, {**self.weights, T + 'A.Plain': value}, 2)
        for fraction in (0, 1.1, float('nan')):
            with self.assertRaises(ValueError):
                op.check_plan(self.rows, self.weights, 1, fraction)

    def test_preflight_reads_count_and_relative_weights_from_shared_plan(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            plan = root / 'orleans-plan.json'
            plan.write_text(json.dumps({'shard_count': 3, 'weights': 'hosted.json'}))
            self.weights[T + 'A.Theory'] = 252.755
            (root / 'hosted.json').write_text(json.dumps(self.weights))
            # Load the planner alongside a non-default plan. Its CLI must honor
            # the file location and count for both committed and candidate weights.
            module = root / 'orleans_partition.py'
            shutil.copyfile(op.__file__, module)
            spec = importlib.util.spec_from_file_location('fixture_orleans_partition', module)
            planner = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(planner)
            with mock.patch.object(planner, 'discover', return_value=self.rows):
                with mock.patch('sys.stdout', new_callable=io.StringIO) as out:
                    self.assertEqual(planner.main(['check-plan']), 0)
                self.assertEqual(json.loads(out.getvalue())['shard_seconds'], [252.755, 0, 0])
                candidate = root / 'candidate.json'
                candidate.write_text(json.dumps({**self.weights, T + 'A.Theory': 920.006}))
                with self.assertRaisesRegex(ValueError, 'exceeding 756s'):
                    planner.main(['check-plan', '--weights', str(candidate)])

    def test_workflow_checks_same_matrix_size_before_build_upload(self):
        workflow = (Path(__file__).parents[1] / 'workflows/ci.yml').read_text()
        prepare = workflow.split('\n  prepare:', 1)[1].split('\n  tests:', 1)[0]
        check = prepare.index('run: python3 .github/scripts/orleans_partition.py check-plan\n')
        self.assertLess(prepare.index('run: dotnet build Sandtable.slnx'), check)
        self.assertLess(check, prepare.index('- name: Retain shared solution build'))


class HostedTests(unittest.TestCase):
    def test_enumerate_latest_successful_hosted_attempts_skips_narrow_and_private_runners(self):
        def reply(*args):
            uri = args[-1]
            if 'workflows/ci.yml' in uri:
                self.assertIn('status=success', uri)
                self.assertIn('branch=main', uri)
                return json.dumps({'workflow_runs': [{'id': i, 'run_attempt': 2} for i in (3, 2, 1)]})
            self.assertIn('/attempts/2/jobs', uri)
            jobs = [] if '/3/' in uri else [{'name': 'orleans (1)', 'conclusion': 'success',
                                             'runner_group_name': 'GitHub Actions' if '/1/' in uri else 'private'}]
            return json.dumps([{'jobs': jobs}])
        with mock.patch.object(hosted, 'gh', side_effect=reply):
            self.assertEqual(list(hosted.successful_runs('owner/repo', 'push', 1)), [(1, 2, 1)])

    def test_verified_artifacts_only_accept_complete_same_attempt_xml(self):
        rows = sorted(op.REQUIRED)
        plan = op.build_plan(rows + list(op.EXCLUDED), dict.fromkeys(rows, 1), 1)
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            directory = root / ('orleans-' + 'a' * 40 + '-2-shard-1')
            directory.mkdir()
            (directory / 'orleans-plan.json').write_text(json.dumps({**plan, 'shard': 1, 'methods': rows}))
            (directory / 'result.xml').write_text(xml([(m, *m.rsplit('.', 1)) for m in rows]))
            self.assertEqual(hosted.hosted_observations(root, 2, 1), ('a' * 40, dict.fromkeys(rows, 1)))
            with self.assertRaisesRegex(ValueError, 'Unexpected shard artifact'):
                hosted.hosted_observations(root, 1, 1)
            with self.assertRaisesRegex(ValueError, 'different shard count'):
                hosted.hosted_observations(root, 2, 2)
            (directory / 'result.xml').unlink()
            with self.assertRaisesRegex(ValueError, 'Expected one Orleans test XML'):
                hosted.hosted_observations(root, 2, 1)

    def test_quoted_theory_arguments_match_xunit_xml_display_names(self):
        row = T + 'A.Theory(role: "first-player")'
        rows = [row, *op.REQUIRED, *op.EXCLUDED]
        weights, report = hosted.propose(rows, [{r'Cna.OrleansHost.Tests.A.Theory(role: \"first-player\")': 12}],
                                         {})
        self.assertEqual(weights[T + 'A.Theory'], 12)
        self.assertEqual(report['row_max_seconds'], {row: 12})

    def test_independent_facts_retain_raw_subsecond_precision(self):
        times = {T + name: seconds for name, seconds in (
            ('A.StageTwoFirst', 152.479), ('A.StageTwoSecond', 196.102),
            ('A.StageThreeFirst', 252.755), ('A.StageThreeSecond', 318.670))}
        rows = [*times, *op.REQUIRED, *op.EXCLUDED]
        weights, _ = hosted.propose(rows, [times], {})
        self.assertEqual(weights, times)
        plan = op.check_plan(rows, {**dict.fromkeys(op.REQUIRED, 0), **weights}, 10)
        self.assertCountEqual(plan['shard_seconds'], [*times.values(), *([0] * 6)])

    def test_sums_raw_per_row_maxima_and_retains_larger_hosted_floors(self):
        theory = T + 'A.Theory'
        first, second = (theory + f'(case: {i})' for i in (1, 2))
        rows = [first, second, *op.REQUIRED, *op.EXCLUDED]
        samples = [{first: 10, second: 1}, {first: 3, second: 6, theory + '(removed)': 700}]
        weights, report = hosted.propose(rows, samples, {theory: 9})
        self.assertEqual(weights, {theory: 16})
        self.assertEqual(report['missing_hosted_rows'], sorted(op.REQUIRED))
        self.assertEqual(report['row_max_seconds'], {first: 10, second: 6})
        self.assertEqual(hosted.propose(rows, samples, weights)[0], weights)
        self.assertEqual(hosted.propose(rows, samples, {theory: 21})[0], {theory: 21})
        weights, report = hosted.propose(rows, [{first: 10}], {theory: 21})
        self.assertNotIn(theory, weights)
        self.assertIn(second, report['missing_hosted_rows'])


class TimeoutTests(unittest.TestCase):
    def test_shard_deadline_survives_without_xml_and_names_pending_theory_case(self):
        script = """import pathlib, sys, time
directory = pathlib.Path(sys.argv[sys.argv.index('--diagnostic-output-directory') + 1])
def event(uid, name, state):
    return f'TestNode = TestNode {{ Uid = TestNodeUid {{ Value = {uid} }}, DisplayName = {name}, Properties = [ {state}TestNodeStateProperty ] }}'
directory.joinpath('test.diag').write_text('\\n'.join([
    event('a', 'A.Done', 'InProgress'), event('a', 'A.Done', 'Passed'),
    event('b', 'A.Theory(i: 1)', 'InProgress'), '']))
time.sleep(30)
"""
        with tempfile.TemporaryDirectory() as temp:
            log = Path(temp) / 'console-attempt-1.log'
            result = op.run_attempt([sys.executable, '-c', script], log, cap=1, bootstrap_cap=10, row_cap=20,
                                    shard=7, planned_rows=['A.Done', 'A.Theory(i: 1)', 'A.Theory(i: 2)'])
            self.assertEqual(result, op.ROW_TIMEOUT)
            with self.assertRaises(ValueError) as error:
                op.verify([temp], 7)
            detail = str(error.exception)
            self.assertIn('Orleans shard 7: Shard exceeded 1s', detail)
            self.assertIn('Active rows: A.Theory(i: 1).', detail)
            self.assertIn('Unfinished rows: A.Theory(i: 1), A.Theory(i: 2).', detail)
            self.assertNotIn('A.Done', detail)
            self.assertIn(detail, log.read_text())


if __name__ == '__main__':
    unittest.main()
