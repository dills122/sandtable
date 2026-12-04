"""Propose ordinary Orleans method weights from verified GitHub-hosted shard artifacts."""
import argparse
import json
import math
from pathlib import Path
import re
import subprocess
import tempfile
import xml.etree.ElementTree as ET

import orleans_partition as partition


SHARD_JOB = re.compile(r'orleans \(([1-9][0-9]*)\)')


def gh(*args):
    return subprocess.check_output(['gh', *args], text=True)


def successful_runs(repo, event, limit):
    """Count successful hosted matrices, skipping narrow PRs without Orleans jobs."""
    base = f'repos/{repo}/actions'
    branch = '&branch=main' if event == 'push' else ''
    page = 1
    found = 0
    while found < limit:
        query = f'event={event}&status=success&per_page=30&page={page}{branch}'
        runs = json.loads(gh('api', f'{base}/workflows/ci.yml/runs?{query}'))['workflow_runs']
        if not runs:
            return
        for run in runs:
            run_id, attempt = run['id'], run['run_attempt']
            pages = json.loads(gh('api', '--paginate', '--slurp',
                                  f'{base}/runs/{run_id}/attempts/{attempt}/jobs?per_page=100'))
            jobs = [job for batch in pages for job in batch['jobs'] if SHARD_JOB.fullmatch(job['name'])]
            if jobs and all(job['conclusion'] == 'success' and job['runner_group_name'] == 'GitHub Actions'
                            for job in jobs):
                yield run_id, attempt, len(jobs)
                found += 1
                if found == limit:
                    return
        page += 1


def hosted_observations(root, attempt, total):
    """Require one verified SHA/attempt matrix before accepting xUnit row timings."""
    directories = sorted(root.iterdir())
    artifact = re.compile(rf'orleans-([0-9a-f]{{40}})-{attempt}-shard-([1-9][0-9]*)')
    shas = set()
    for directory in directories:
        match = artifact.fullmatch(directory.name)
        partition.require(match, f'Unexpected shard artifact: {directory.name}')
        shas.add(match[1])
        plan = json.loads((directory / 'orleans-plan.json').read_text())
        partition.require(plan['shard'] == int(match[2]), f'Mismatched artifact shard: {directory.name}')
    partition.require(len(shas) == 1, 'Expected one tested SHA in the hosted attempt')
    partition.verify(directories, total)
    observed = {}
    for directory in directories:
        # verify() already required exactly one passing xUnit report and checked
        # its assembly and method counts against the complete matrix allocation.
        for test in ET.parse(next(directory.glob('*.xml'))).findall('.//test'):
            key = test.attrib['name']
            seconds = float(test.attrib['time'])
            partition.require(math.isfinite(seconds) and seconds >= 0, f'Invalid xUnit duration: {key}')
            partition.require(key not in observed, f'Duplicate xUnit display name: {key}')
            observed[key] = seconds
    return shas.pop(), observed


def propose(rows, observations, baseline):
    counts = partition.inventory(rows)
    target = sorted(row for row in rows if partition.method_of(row) in counts)
    maxima = {}
    for sample in observations:
        for row in target:
            # xUnit escapes quotes and backslashes in its XML display names after
            # XML entity decoding. Encode the discovered name for exact lookup.
            key = json.dumps(row, ensure_ascii=False)[1:-1]
            if key in sample:
                maxima[row] = max(maxima.get(row, 0), sample[key])
    missing = [row for row in target if row not in maxima]
    incomplete = {partition.method_of(row) for row in missing}
    costs = {m: [] for m in counts if m not in incomplete}
    for row, seconds in maxima.items():
        method = partition.method_of(row)
        if method in costs:
            costs[method].append(seconds)
    weights = {m: max(baseline.get(m, 0), math.fsum(times)) for m, times in costs.items()}
    return weights, {'row_max_seconds': maxima, 'missing_hosted_rows': missing}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repo', default='dills122/sandtable')
    parser.add_argument('--runs', type=int, default=3, help='Successful Orleans matrices per source (main pushes and PRs)')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--report', type=Path, required=True)
    args = parser.parse_args()
    partition.require(args.runs >= 1, 'Need at least one run per source')
    partition.require(len({p.resolve() for p in (args.output, args.report, partition.WEIGHTS, partition.PLAN_FILE)}) == 4,
                      'Use separate proposal and report files outside the committed plan and weights paths')
    rows = partition.discover()
    sources, observations = [], []
    for event in ('push', 'pull_request'):
        runs = list(successful_runs(args.repo, event, args.runs))
        partition.require(runs, f'No successful hosted Orleans matrices for {event}')
        for run_id, attempt, total in runs:
            with tempfile.TemporaryDirectory() as temp:
                gh('run', 'download', str(run_id), '--repo', args.repo, '--dir', temp,
                   '--pattern', f'orleans-*-{attempt}-shard-*')
                sha, sample = hosted_observations(Path(temp), attempt, total)
            sources.append({'event': event, 'run': run_id, 'attempt': attempt, 'tested_sha': sha})
            observations.append(sample)
    weights, report = propose(rows, observations, json.loads(partition.WEIGHTS.read_text()))
    args.output.write_text(json.dumps(weights, indent=1, sort_keys=True) + '\n')
    args.report.write_text(json.dumps({**report, 'runs': sources}, indent=2, sort_keys=True) + '\n')
    print(f'Proposed {len(weights)} method weights from {len(sources)} hosted matrices.')
    missing = report['missing_hosted_rows']
    if missing:
        print('Missing hosted rows (incomplete methods omitted):\n' + '\n'.join(missing))
    return int(bool(missing))


if __name__ == '__main__':
    raise SystemExit(main())
