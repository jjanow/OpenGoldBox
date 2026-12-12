#!/usr/bin/env python3
"""Ghidra's function entries of a retrore project, every unit, as a JSON list of "unit:off" strings (s175).

  python3 -I tools/scripts/ledger/pod_funcs.py --project <your own import> --export <name>.export --out funcs.json

Runs one `retrore batch` (inventory per unit, functions only). Use a private import of the export
(`retrore ghidra import EXPORT SCRATCH/name`), never the shared projects, and stop its worker afterwards.
"""
import argparse
import json
import subprocess


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--project', required=True)
    ap.add_argument('--export', required=True)
    ap.add_argument('--out', required=True)
    a = ap.parse_args()
    units = [u['name'] for u in json.load(open(a.export + '/map.json'))['units']]
    reqs = []
    for u in units:
        for off in (0, 1000):  # root has about 800 functions; no unit has 2000
            reqs.append({'command': 'inventory', 'unit': u, 'limit': 1000, 'offset': off, 'compact': True,
                         'fields': ['functions']})
    r = subprocess.run(['retrore', 'batch', '--project', a.project, '--json'], input=json.dumps(reqs),
                       capture_output=True, text=True, check=True)
    d = json.loads(r.stdout)
    out = []
    for row in d['results']:
        res = row.get('result') or {}
        for f in res.get('functions', []):
            out.append(f['entry'])
    out = sorted(set(out))
    json.dump(out, open(a.out, 'w'), indent=0)
    print(len(out), 'functions in', len(units), 'units')


if __name__ == '__main__':
    main()
