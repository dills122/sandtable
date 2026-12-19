"""Run isolated, deterministic full-game HTTP soak workers and collect first-failure evidence."""
import argparse
import concurrent.futures
import hashlib
import json
import pathlib
import shlex
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
DLL = ROOT / 'artifacts/bin/Cna.LoadHarness/release/Cna.LoadHarness.dll'
STOPS = ('game-end', 'stage2', 'turn2-reserve', 'turn2-movement-complete', 'turn2-first-side-complete', 'turn2-stage2-preamble-complete', 'turn2-complete', 'turn3-stage1-complete')


def bounded(low, high):
    def parse(text):
        if not text.isascii() or not text.isdecimal() or not low <= int(text) <= high:
            raise argparse.ArgumentTypeError(f'expected integer in {low}..{high}')
        return int(text)
    return parse


def arguments(argv):
    parser = argparse.ArgumentParser(description=__doc__)
    group = parser.add_mutually_exclusive_group()
    group.add_argument('--seeds', type=bounded(1, 10000), help='consecutive seed count, default 1')
    group.add_argument('--seed-file', type=pathlib.Path, help='one distinct unsigned decimal seed per line')
    parser.add_argument('--first-seed', type=bounded(0, 2**64 - 1), help='first consecutive seed, default 100')
    parser.add_argument('--until', choices=STOPS, default='game-end')
    parser.add_argument('--parallel', type=bounded(1, 16), default=1)
    parser.add_argument('--scenario', choices=('wells-v2', 'standard', 'contact', 'combat'), default='wells-v2')
    parser.add_argument('--store', choices=('sqlite', 'postgres'), default='sqlite')
    parser.add_argument('--replay-every', type=bounded(1, 100000), default=10)
    parser.add_argument('--max-steps', type=bounded(1, 100000), default=1024)
    parser.add_argument('--report', choices=('json+md',), default='json+md')
    parser.add_argument('--output', type=pathlib.Path, required=True, help='new report directory')
    args = parser.parse_args(argv)
    if args.seed_file is not None:
        if args.first_seed is not None:
            parser.error('--first-seed requires consecutive seeds')
        try:
            seeds = [bounded(0, 2**64 - 1)(line.strip()) for line in args.seed_file.read_text().splitlines()
                     if line.strip()]
        except (OSError, ValueError, argparse.ArgumentTypeError) as error:
            parser.error(str(error))
        if not seeds or len(seeds) != len(set(seeds)):
            parser.error('seed file must contain distinct seeds')
    else:
        first = args.first_seed if args.first_seed is not None else 100
        seeds = list(range(first, first + (args.seeds or 1)))
        if seeds[-1] >= 2**64:
            parser.error('seed range exceeds uint64')
    return args, seeds


def repro(args, row, finding):
    # RNG seed plus first failing prefix is enough. Reacquire references and credentials
    # on replay. Never serialize the private journal or an entire successful suffix.
    return shlex.join(['python3', 'tools/Cna.LoadHarness/soak.py', '--scenario', args.scenario,
                       '--store', args.store, '--until', args.until, '--first-seed', str(row['seed']),
                       '--replay-every', str(args.replay_every), '--max-steps',
                       str(min(args.max_steps, finding['step'] + 1)), '--output', f"repro-{row['seed']}"])


def binary_hashes():
    names = ('Cna.LoadHarness.dll', 'Cna.OrleansHost.dll', 'Cna.Core.dll')
    return {name: hashlib.sha256((DLL.parent / name).read_bytes()).hexdigest() for name in names}


def main(argv=None):
    args, seeds = arguments(argv)
    if not DLL.is_file():
        raise SystemExit('Build tools/Cna.LoadHarness/Cna.LoadHarness.csproj in Release first.')
    args.output.mkdir(parents=True, exist_ok=False)
    version = subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=ROOT, text=True).strip()

    def worker(seed):
        binaries = binary_hashes()
        path = args.output / f'seed-{seed}.json'
        with tempfile.TemporaryDirectory(prefix='soak-host-') as content_root, (
            args.output / f'seed-{seed}.log'
        ).open('w') as log:
            result = subprocess.run(['dotnet', str(DLL), '--soak-seed', str(seed), args.scenario, args.store,
                                     args.until, str(args.replay_every), str(args.max_steps), str(path.resolve())],
                                    cwd=content_root, stdout=log, stderr=log)
        if path.is_file():
            row = json.loads(path.read_text())
            if result.returncode != (0 if row['status'] in ('boundary', 'game-end') else 1):
                row['status'] = 'error'
        else:
            row = dict(seed=seed, status='error', steps=None, findings=[], firstDeadEnd=None)
        row['binarySha256'] = binaries
        row['exitCode'] = result.returncode
        for finding in row['findings']:
            finding['repro'] = repro(args, row, finding)
        path.write_text(json.dumps(row, indent=2) + '\n')
        print(f"seed {seed}: {row['status']} after {row['steps']} steps", flush=True)
        return row

    if args.parallel == 1:
        rows = [worker(seed) for seed in seeds]
    else:
        pool = concurrent.futures.ThreadPoolExecutor(max_workers=args.parallel)
        try:
            rows = list(pool.map(worker, seeds))
        finally:
            pool.shutdown(cancel_futures=True)
    report = dict(commit=version, scenario=args.scenario, until=args.until, store=args.store,
                  replayEvery=args.replay_every, maxSteps=args.max_steps, parallel=args.parallel, seeds=rows)
    (args.output / 'report.json').write_text(json.dumps(report, indent=2) + '\n')
    lines = ['# HTTP bot soak', '', f'{args.scenario}, {args.store}, {args.until}, commit `{version}`.', '',
             '| Seed | Status | Steps | Accepted refs | First dead end | Wall ms | CPU ms | Sampled peak RSS bytes |',
             '|---:|---|---:|---:|---:|---:|---:|---:|']
    for row in rows:
        fields = [row.get(key) for key in ('seed', 'status', 'steps', 'offersChecked', 'firstDeadEnd',
                                          'elapsedMs', 'cpuMs', 'sampledPeakRssBytes')]
        lines.append('| ' + ' | '.join('—' if field is None else str(field) for field in fields) + ' |')
    for row in rows:
        for finding in row['findings']:
            lines.extend(['', f"Seed {row['seed']}, step {finding['step']}, `{finding['code']}` at "
                          f"`{finding['position']}`. See [choice and repro](seed-{row['seed']}.json)."])
        if row.get('terminal'):
            lines.extend(['', f"Seed {row['seed']} game result: `{json.dumps(row['terminal'])}`."])
    (args.output / 'report.md').write_text('\n'.join(lines) + '\n')
    return int(any(row['status'] not in ('boundary', 'game-end') for row in rows))


if __name__ == '__main__':
    sys.exit(main())
