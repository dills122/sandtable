"""Deterministic, proof-carrying shards for the Orleans host (Postgres/Marten) test module.

Cna.OrleansHost.Tests is dominated by one partial class whose rows run serially
in a single process. This splits the module by
test method (all rows of a theory stay together) across N parallel CI jobs and
proves, at aggregate time, that the shards ran every discovered row exactly once.

Subcommands (run from the repository root):
  matrix                        print the configured PR shard indices
  check-plan                    require measured method weights and predicted headroom
  execute --shard I [--total N]   discover, run shard I (one retry for bootstrap
                                timeout or native crash), then check its report
  verify  [--total N] DIR...      require shards 1..N, one identical plan, a
                                disjoint complete method allocation and a fully
                                passing, exactly matching report per shard
"""
import argparse
import hashlib
import json
import math
from pathlib import Path
import os
import re
import signal
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET

ASSEMBLY = 'Cna.OrleansHost.Tests'
PROJECT = 'tests/Cna.OrleansHost.Tests/Cna.OrleansHost.Tests.csproj'
BINARY = 'artifacts/bin/Cna.OrleansHost.Tests/release/Cna.OrleansHost.Tests.dll'
PLAN_FILE = Path(__file__).with_name('orleans-plan.json')
PR_PLAN = json.loads(PLAN_FILE.read_text())
SHARD_COUNT = PR_PLAN['shard_count']
if type(SHARD_COUNT) is not int or SHARD_COUNT < 1:
    raise ValueError('The Orleans PR plan must specify a positive integer shard_count')
WEIGHTS = PLAN_FILE.parent / PR_PLAN['weights']
ATTEMPT_CAP = 18 * 60
BOOTSTRAP_CAP = 3 * 60
ROW_CAP = 6 * 60
BOOTSTRAP_TIMEOUT = 124
ROW_TIMEOUT = 125
ATTEMPTS = 2
NATIVE_CRASH = {139, -signal.SIGSEGV}
DUMP_LIMIT = 64 * 1024 * 1024  # One triage dump per attempt, at most two attempts.

# Rows deliberately not run in PR CI (covered by orleans-slow.yml / the nightly
# workflow). Identical to the former --filter-not-display-name list.
EXCLUDED = frozenset({
    'Cna.OrleansHost.Tests.GrazianiPregameJournalTests.FinalizedRealSupplyPlanSurvivesFreshHostReplayWithoutStartingTheGame',
    'Cna.OrleansHost.Tests.CampaignDurableAuthorityJournalTests.RecommendationConnectorGivesGroundedAdviceAgainstARealCampaign',
    'Cna.OrleansHost.Tests.CampaignDurableAuthorityJournalTests.RecommendationConnectorGivesGroundedReserveAdviceAgainstARealCampaign',
    'Cna.OrleansHost.Tests.CampaignDurableAuthorityJournalTests.RecommendationConnectorGivesGroundedMovementAdviceAgainstARealCampaign',
    'Cna.OrleansHost.Tests.CampaignDurableAuthorityJournalTests.RecommendationConnectorGivesGroundedSecondReserveAdviceAgainstARealCampaign',
})

# Same rows verify_orleans_results.py always required, now checked across all shards.
REQUIRED = frozenset({
    'Cna.OrleansHost.Tests.TemporaryCampaignGrainTests.InProcessHostMatchesDirectCoreAndDeduplicatesConcurrentRequests',
    'Cna.OrleansHost.Tests.TemporaryCampaignGrainTests.SystemProgressionStopsForHumanAndRestartLosesTemporaryCampaign',
    'Cna.OrleansHost.Tests.TemporaryCampaignGrainTests.TwelveStepTraceStopsAtUnsupportedCombatWithoutGuessingTerminal',
})


def require(condition, message):
    if not condition:
        raise ValueError(message)


def method_of(row_name):
    return row_name.split('(', 1)[0]


def parse_listing(text):
    """Display names from `--list-tests` output (rows are the two-space-indented lines)."""
    return [line[2:].rstrip() for line in text.splitlines() if line.startswith('  ') and line.strip()
            and not line.strip().startswith('duration:')]


def inventory(rows):
    """method -> discovered row count, with the documented exclusions removed."""
    require(rows and len(set(rows)) == len(rows), 'Discovery produced no rows or duplicate rows')
    counts = {}
    for row in rows:
        method = method_of(row)
        require(method.startswith(ASSEMBLY + '.'), 'Foreign row discovered: ' + row)
        counts[method] = counts.get(method, 0) + 1
    require(EXCLUDED.issubset(counts), 'An excluded method is no longer discovered; update EXCLUDED')
    require(REQUIRED.issubset(counts), 'A required method is no longer discovered')
    return {method: count for method, count in counts.items() if method not in EXCLUDED}


def assign(counts, weights, total):
    """Longest-processing-time-first. Unknown methods get the median known weight."""
    require(total >= 1, 'Need at least one shard')
    known = sorted(weights[m] for m in counts if m in weights)
    default = known[len(known) // 2] if known else 1.0
    order = sorted(counts, key=lambda m: (-weights.get(m, default), m))
    loads, shards = [0.0] * total, [[] for _ in range(total)]
    for method in order:
        index = min(range(total), key=lambda i: (loads[i], i))
        shards[index].append(method)
        loads[index] += weights.get(method, default)
    return [sorted(s) for s in shards]


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(',', ':')).encode()).hexdigest()


def build_plan(rows, weights, total):
    counts = inventory(rows)
    shards = assign(counts, weights, total)
    return {'total_shards': total, 'counts': counts, 'shards': shards,
            'plan_sha256': digest({'counts': counts, 'shards': shards})}


def check_plan(rows, weights, total, fraction=0.70):
    """Preflight the ordinary CI matrix using its actual method-level allocation."""
    require(0 < fraction <= 1, 'Budget fraction must be in (0, 1]')
    active = [row for row in rows if method_of(row) not in EXCLUDED]
    missing = sorted(row for row in active if method_of(row) not in weights)
    require(not missing, 'Missing Orleans method weight for rows: ' + ', '.join(missing))
    methods = {method_of(row) for row in active}
    invalid = sorted(m for m in methods if type(weights[m]) not in (int, float)
                     or not math.isfinite(weights[m]) or weights[m] < 0)
    require(not invalid, 'Invalid Orleans weight for: ' + ', '.join(invalid))

    plan = build_plan(rows, weights, total)
    loads = [math.fsum(weights[m] for m in shard) for shard in plan['shards']]
    slowest = loads.index(max(loads))
    budget = ATTEMPT_CAP * fraction
    if loads[slowest] > budget:
        oversized = sorted(m for m in plan['counts'] if weights[m] > budget)
        units = [f'{method} ({weights[method]:.2f}s): '
                 + ', '.join(sorted(row for row in active if method_of(row) == method)) for method in oversized]
        rows_on_shard = sorted(row for row in active if method_of(row) in plan['shards'][slowest])
        message = (f'Orleans shard {slowest + 1} predicts {loads[slowest]:.2f}s, '
                   f'exceeding {budget:g}s ({fraction:.1%} of {ATTEMPT_CAP}s). '
                   f'Planned rows: {", ".join(rows_on_shard)}')
        if units:
            message += '\nIndividual methods over budget:\n' + '\n'.join(units)
        raise ValueError(message)
    return {'shard_ids': list(range(1, plan['total_shards'] + 1)), 'shard_seconds': loads,
            'budget_seconds': budget}


def check_report(directory, expected_counts):
    """One passing xUnit XML whose rows exactly match the expected per-method counts."""
    reports = list(Path(directory).glob('*.xml'))
    require(len(reports) == 1, f'Expected one Orleans test XML in {directory}, found {len(reports)}')
    assembly = ET.parse(reports[0]).getroot().find('assembly')
    require(assembly is not None and Path(assembly.attrib.get('name', '')).stem == ASSEMBLY, 'Wrong Orleans test assembly')
    rows = assembly.findall('.//test')
    names = [row.attrib.get('name', '') for row in rows]
    require(int(assembly.attrib['total']) == len(rows) and int(assembly.attrib['passed']) == len(rows)
            and all(int(assembly.attrib[k]) == 0 for k in ('failed', 'errors', 'skipped', 'not-run'))
            and all(r.attrib.get('result') == 'Pass' for r in rows)
            and all(names) and len(set(names)) == len(names), 'Incomplete or failed Orleans test rows')
    seen = {}
    for row in rows:
        method = row.attrib.get('type', '') + '.' + row.attrib.get('method', '')
        seen[method] = seen.get(method, 0) + 1
    require(seen == expected_counts, 'Executed rows differ from the planned shard rows')
    return seen


def verify(directories, total):
    directories = list(directories)
    timeouts = [path.read_text().strip() for directory in directories
                if (path := Path(directory) / 'orleans-timeout.txt').is_file()]
    require(not timeouts, '\n'.join(timeouts))
    plans = {}
    for directory in directories:
        plan = json.loads((Path(directory) / 'orleans-plan.json').read_text())
        index = plan['shard']
        require(isinstance(index, int) and 1 <= index <= total and index not in plans, f'Bad or duplicate shard {index}')
        require(plan['total_shards'] == total, 'Shard ran with a different shard count')
        plans[index] = (directory, plan)
    require(sorted(plans) == list(range(1, total + 1)), 'Missing Orleans shard results')
    first = plans[1][1]
    require(all(p['plan_sha256'] == first['plan_sha256'] and p['counts'] == first['counts']
                and p['shards'] == first['shards'] for _, p in plans.values()), 'Shards disagree on the plan')
    require(digest({'counts': first['counts'], 'shards': first['shards']}) == first['plan_sha256'], 'Plan digest mismatch')
    allocated = [m for shard in first['shards'] for m in shard]
    require(len(allocated) == len(set(allocated)) and set(allocated) == set(first['counts']), 'Allocation is not disjoint and complete')
    executed = {}
    for index, (directory, plan) in plans.items():
        shard_methods = first['shards'][index - 1]
        require(plan['methods'] == shard_methods, 'Shard ran a different method set than planned')
        executed.update(check_report(directory, {m: first['counts'][m] for m in shard_methods}))
    require(REQUIRED.issubset(executed), 'Required Orleans rows missing from the union')
    total_rows = sum(executed.values())
    return {'module': ASSEMBLY, 'shards': total, 'methods': len(executed), 'rows': total_rows}


def discover(binary=BINARY):
    result = subprocess.run(['dotnet', 'exec', binary, '--list-tests', '--pre-enumerate-theories', 'on', '--no-ansi'], capture_output=True, text=True, check=True, timeout=300)
    return parse_listing(result.stdout)


class RowProgress:
    """Track MTP TestNode lifecycle messages by UID, not method (theories may overlap)."""
    event = re.compile(r'TestNode = TestNode \{ Uid = TestNodeUid \{ Value = ([^}]+) \}, DisplayName = (.*?), Properties = \[')
    state = re.compile(r'\b(InProgress|Passed|Failed|Skipped|Error|Timeout|Cancelled|Canceled)TestNodeStateProperty\b')

    def __init__(self):
        self.active = {}
        self.finished = set()
        self.started = False
        self.pending = None

    def observe(self, line, now):
        event = self.event.search(line)
        if event:
            self.pending = event.groups()
        state = self.state.search(line)
        if not self.pending or not state:
            return None
        # A terminal record may span multiple lines when it contains captured output.
        uid, name = self.pending
        self.pending = None
        outcome = state.group(1)
        if outcome == 'InProgress' and uid not in self.active:
            self.started = True
            self.active[uid] = (name, now)
            return f'START {name}'
        if outcome != 'InProgress' and uid in self.active:
            name, start = self.active.pop(uid)
            self.finished.add(name)
            return f'FINISH {name} ({now - start:.1f}s, {outcome})'
        return None

    def expired(self, now, cap):
        return [name for name, start in self.active.values() if now - start >= cap]


def stop_process(process):
    """Terminate the entire test process group, including any child host."""
    try:
        os.killpg(process.pid, signal.SIGTERM)
        process.wait(timeout=10)
    except (subprocess.TimeoutExpired, ProcessLookupError):
        pass
    finally:
        # The leader may exit before its child hosts; reap the whole group.
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
        process.wait()


def crash_environment(scratch):
    # Even a triage dump can contain stack data. Never pass runner credentials
    # or the job environment to a dump-enabled process.
    keys = ('HOME', 'PATH', 'LANG', 'DOTNET_ROOT', 'NUGET_PACKAGES', 'DOTNET_NOLOGO',
            'DOTNET_CLI_TELEMETRY_OPTOUT', 'TESTINGPLATFORM_TELEMETRY_OPTOUT')
    return {**{key: os.environ[key] for key in keys if key in os.environ},
            'DOTNET_DbgEnableMiniDump': '1', 'DOTNET_DbgMiniDumpType': '3',
            'DOTNET_EnableCrashReport': '1',
            'DOTNET_DbgMiniDumpName': str(Path(scratch).resolve() / 'crash-%p-%t.dmp')}


def retain_crash(scratch, destination, attempt, status):
    """Keep one bounded dump and only module/offset pairs from the crashing thread."""
    destination.mkdir(parents=True, exist_ok=True)
    summary = [f'{attempt}: native crash (exit {status})']
    for dump in sorted(Path(scratch).glob('*.dmp')):
        if dump.is_symlink() or not dump.is_file():
            continue
        if 0 < dump.stat().st_size <= DUMP_LIMIT:
            (destination / f'{attempt}.dmp').write_bytes(dump.read_bytes())
            summary.append('Triage dump retained.')
            break
    else:
        summary.append('Dump missing, empty or over size limit.')
    for report in sorted(Path(scratch).glob('*.crashreport.json')):
        if report.is_symlink() or report.stat().st_size > DUMP_LIMIT:
            continue
        try:
            threads = json.loads(report.read_text())['payload']['threads']
            thread = next(t for t in threads if str(t.get('crashed')).lower() == 'true')
            for frame in thread['stack_frames'][:60]:
                module = Path(frame.get('native_module') or frame.get('filename') or 'unknown').name
                offset = str(frame.get('native_image_offset') or frame.get('native_address'))
                if re.fullmatch(r'[\w.+-]{1,100}', module) and re.fullmatch(r'(0x)?[\da-fA-F]{1,16}', offset):
                    summary.append(f'  {module}+{offset}')
            break
        except (OSError, ValueError, KeyError, TypeError, AttributeError, StopIteration):
            continue
    text = '\n'.join(summary)
    (destination / f'{attempt}.txt').write_text(text + '\n')
    print(text, flush=True)


def run_attempt(command, log_path, cap=ATTEMPT_CAP, bootstrap_cap=BOOTSTRAP_CAP, row_cap=ROW_CAP,
                *, shard=None, planned_rows=()):
    """Flush runner and row lifecycle logs while bounding bootstrap, each row and the shard."""
    # MTP trace messages include row UIDs and state transitions even when dotnet test
    # buffers console output. A unique directory keeps old attempts out of the watchdog.
    diagnostics = Path(tempfile.mkdtemp(prefix=f'{log_path.stem}-diagnostics-', dir=log_path.parent))
    command = [*command, '--diagnostic', '--diagnostic-synchronous-write',
               '--diagnostic-output-directory', str(diagnostics.resolve()), '--no-ansi']
    progress = RowProgress()
    offsets = {}
    start = time.monotonic()
    raw_path = diagnostics / 'runner.log'
    with raw_path.open('w') as raw, raw_path.open() as console, log_path.open('w', buffering=1) as log:
        def emit(line):
            print(line, flush=True)
            print(line, file=log, flush=True)

        def drain():
            for line in console:
                emit(line.rstrip('\n'))
            for path in diagnostics.glob('*.diag'):
                with path.open() as stream:
                    stream.seek(offsets.get(path, 0))
                    while line := stream.readline():
                        if not line.endswith('\n'):
                            break  # writer may still be writing this record; read it again
                        offsets[path] = stream.tell()
                        message = progress.observe(line, time.monotonic())
                        if message:
                            emit(message)

        crash_dir = os.getenv('ORLEANS_CRASH_DIR')
        with tempfile.TemporaryDirectory() as scratch, subprocess.Popen(
                command, stdout=raw, stderr=subprocess.STDOUT, start_new_session=True,
                env=crash_environment(scratch) if crash_dir else None) as process:
            while True:
                drain()
                status = process.poll()
                if status is not None:
                    drain()
                    if status in NATIVE_CRASH and crash_dir:
                        retain_crash(scratch, Path(crash_dir), log_path.stem, status)
                    # A report-less process failure after work began is not a bootstrap retry.
                    return ROW_TIMEOUT if status in (BOOTSTRAP_TIMEOUT, ROW_TIMEOUT) and progress.started else status
                now = time.monotonic()
                expired = progress.expired(now, row_cap)
                if expired:
                    reason = f'Row exceeded {row_cap}s: {", ".join(expired)}'
                    status = ROW_TIMEOUT
                elif not progress.started and now - start >= bootstrap_cap:
                    reason = f'No row started within {bootstrap_cap}s'
                    status = BOOTSTRAP_TIMEOUT
                elif now - start >= cap:
                    reason = f'Shard exceeded {cap}s'
                    status = ROW_TIMEOUT
                else:
                    time.sleep(0.25)
                    continue
                active = sorted(name for name, _ in progress.active.values())
                unfinished = sorted(set(planned_rows) - progress.finished)
                detail = (f'Orleans shard {shard}: {reason}. Active rows: {", ".join(active) or "none"}. '
                          f'Unfinished rows: {", ".join(unfinished) or "none"}.')
                try:
                    emit('::error::' + detail)
                    (log_path.parent / 'orleans-timeout.txt').write_text(detail + '\n')
                finally:
                    stop_process(process)
                drain()
                return status


def crash_without_failures(results):
    """A crash can precede report creation. Reject conflicting or unreadable evidence."""
    try:
        for path in results.rglob('*'):
            if path.suffix == '.diag':
                # Synchronous MTP events survive a crash before xUnit flushes.
                with path.open() as stream:
                    if any(re.search(r'(Failed|Error|Timeout)TestNodeStateProperty\b', line) for line in stream):
                        return False
            if path.suffix.lower() not in ('.xml', '.trx'):
                continue
            root = ET.parse(path).getroot()
            if root.tag.split('}')[-1] not in ('assemblies', 'TestRun'):
                return False
            for node in root.iter():
                tag = node.tag.split('}')[-1]
                if tag in ('failure', 'error', 'ErrorInfo'):
                    return False
                if any(int(node.get(key, '0')) for key in ('failed', 'errors', 'error', 'timeout', 'aborted')):
                    return False
                if tag == 'test' and node.get('result') not in ('Pass', 'Skip', 'NotRun'):
                    return False
                if (tag == 'UnitTestResult' or 'outcome' in node.attrib) and node.get('outcome') not in (
                        'Passed', 'Completed', 'NotExecuted'):
                    return False
    except (ET.ParseError, OSError, ValueError, LookupError):
        return False
    return True


def execute(shard, total, results, runner=run_attempt, discoverer=discover, attempts=ATTEMPTS, weights_path=None):
    weights = json.loads(Path(weights_path or WEIGHTS).read_text())
    rows = discoverer()
    plan = build_plan(rows, weights, total)
    require(1 <= shard <= total, 'Shard out of range')
    methods = plan['shards'][shard - 1]
    require(methods, 'Empty shard')
    planned_rows = [row for row in rows if method_of(row) in methods]
    results = Path(results)
    results.mkdir(parents=True, exist_ok=True)
    retries = results / 'native-crash-retries.txt'
    retries.unlink(missing_ok=True)
    (results / 'orleans-plan.json').write_text(json.dumps({**plan, 'shard': shard, 'methods': methods}, indent=1, sort_keys=True))
    status = 1
    attempts = min(attempts, ATTEMPTS)  # Bootstrap and native crashes share one retry.
    for attempt in range(1, attempts + 1):
        (results / 'orleans-timeout.txt').unlink(missing_ok=True)
        for stale in [*results.glob('*.xml'), *results.glob('*.trx')]:
            stale.unlink()
        command = ['dotnet', 'test', '--project', PROJECT, '--configuration', 'Release', '--no-build', '--no-restore',
                   '--report-xunit-xml', '--results-directory', str(results), '--filter-method', *methods]
        log = results / f'console-attempt-{attempt}.log'
        status = runner(command, log, shard=shard, planned_rows=planned_rows)
        if status == 0:
            break
        if status in NATIVE_CRASH:
            retry = attempt < attempts and crash_without_failures(results)
            # Even a complete XML flushed just before a crash cannot prove success.
            for report in [*results.glob('*.xml'), *results.glob('*.trx')]:
                report.rename(results / f'attempt-{attempt}-{report.name}.crashed')
            if retry:
                retries.write_text('1\n')
                print(f'::warning::RETRIED AFTER NATIVE CRASH (#721) Orleans shard {shard}, '
                      f'attempt {attempt}, exit {status}, native_crash_retries=1', flush=True)
                continue
        if status != BOOTSTRAP_TIMEOUT or list(results.glob('*.xml')) or list(results.glob('*.trx')):
            print(f'::error::Orleans shard {shard} failed on attempt {attempt} (exit {status}). No retry.', flush=True)
            return status
        if attempt == attempts:
            print(f'::error::Orleans shard {shard} timed out before any row started after {attempts} attempts (exit {status}).', flush=True)
            return status
        print(f'::warning::Orleans shard {shard} timed out before any row started on attempt {attempt} (exit {status}). Retrying bootstrap once.', flush=True)
    check_report(results, {m: plan['counts'][m] for m in methods})
    print(json.dumps({'shard': shard, 'methods': len(methods), 'rows': sum(plan['counts'][m] for m in methods)}, sort_keys=True))
    return 0


def main(argv):
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest='command', required=True)
    sub.add_parser('matrix')
    run = sub.add_parser('execute')
    run.add_argument('--shard', type=int, required=True)
    run.add_argument('--total', type=int, default=SHARD_COUNT)
    run.add_argument('--results', default='artifacts/orleans-results')
    run.add_argument('--weights', type=Path, default=None, help='Optional timing hints (default: PR CI weights)')
    preflight = sub.add_parser('check-plan')
    preflight.add_argument('--weights', type=Path, help='Check a candidate instead of the configured weights')
    preflight.add_argument('--budget-fraction', type=float, default=os.getenv('ORLEANS_PLAN_BUDGET_FRACTION') or '0.70')
    check = sub.add_parser('verify')
    check.add_argument('--total', type=int, default=SHARD_COUNT)
    check.add_argument('directories', nargs='+')
    args = parser.parse_args(argv)
    if args.command == 'matrix':
        print(json.dumps(list(range(1, SHARD_COUNT + 1))))
        return 0
    if args.command == 'execute':
        return execute(args.shard, args.total, args.results, weights_path=args.weights)
    if args.command == 'check-plan':
        weights = json.loads((args.weights or WEIGHTS).read_text())
        print(json.dumps(check_plan(discover(), weights, SHARD_COUNT, args.budget_fraction)))
    else:
        print(json.dumps(verify(args.directories, args.total), sort_keys=True))
    return 0


if __name__ == '__main__':
    try:
        sys.exit(main(sys.argv[1:]))
    except ValueError as error:
        sys.exit(str(error))
