"""Plots of ChainBench's numbers (Phase 7.4): chains as lines and dots, primitives as outlines, axes,
ticks, labels, legends and curves only (never a character, a mesh of the game, a texture or a capture). ChainBench runs it with -images
and only while no character is loaded in its process (ruling 5's guard).

Usage: python -I Tools/chain_bench_plot.py <bench csv dir> <png dir>
Reads ib1_shake_tips.csv, ib3_lateral_ratio.csv, ib3_lateral_chains.csv, ib4_wind_chains.csv, ib5_sweeps.csv when present; writes one PNG
per figure and prints their names.
"""
import csv
import math
import os
import sys

sys.stdout.reconfigure(encoding='utf-8')
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt  # noqa: E402


def rows(path):
    if not os.path.exists(path):
        return []
    with open(path, encoding='utf-8-sig', newline='') as f:
        return list(csv.DictReader(f))


def safe(name):
    return ''.join(c if c.isalnum() or c in '-_' else '_' for c in name)[:80]


def chain_lines(ax, pts, parents, color, label, plane=(0, 1)):
    """a chain as segments parent -> child and its particles as dots, projected on two axes"""
    first = True
    for i, p in parents.items():
        if p >= 0 and p in pts and i in pts:
            a, b = pts[p], pts[i]
            ax.plot([a[plane[0]], b[plane[0]]], [a[plane[1]], b[plane[1]]], '-', color=color, linewidth=1, label=label if first else None)
            first = False
    xs = [v[plane[0]] for v in pts.values()]
    ys = [v[plane[1]] for v in pts.values()]
    ax.plot(xs, ys, 'o', color=color, markersize=2)


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    written = []

    # IB1: the tips' x over the canonical shake, HS2 against the new chain
    by = {}
    for r in rows(os.path.join(src, 'ib1_shake_tips.csv')):
        by.setdefault(r['label'], {}).setdefault(r['model'], []).append((int(r['tick']) / 60.0, float(r['x'])))
    for label, models in by.items():
        fig, ax = plt.subplots(figsize=(6, 3.5))
        for m, pts in models.items():
            pts.sort()
            ax.plot([p[0] for p in pts], [p[1] for p in pts], label=m)
        ax.axvline(0.65, color='grey', linewidth=0.5)
        ax.set_xlabel('time (s)'); ax.set_ylabel('tip x (units)'); ax.set_title('shake: ' + label); ax.legend()
        name = 'ib1_' + safe(label) + '.png'
        fig.tight_layout(); fig.savefig(os.path.join(out, name), dpi=90); plt.close(fig); written.append(name)

    # IB3: the largest neighbour-gap ratio over time, and the chains at the worst tick (top view) with the sphere
    by = {}
    for r in rows(os.path.join(src, 'ib3_lateral_ratio.csv')):
        by.setdefault(r['sample'], {}).setdefault(r['model'], []).append((int(r['tick']) / 60.0, float(r['ratio'])))
    for sample, models in by.items():
        fig, ax = plt.subplots(figsize=(6, 3.5))
        for m, pts in models.items():
            ax.plot([p[0] for p in pts], [p[1] for p in pts], label=m)
        ax.set_xlabel('time (s)'); ax.set_ylabel('largest gap / rest'); ax.set_title('lateral push: ' + sample); ax.legend()
        name = 'ib3_ratio_' + safe(sample) + '.png'
        fig.tight_layout(); fig.savefig(os.path.join(out, name), dpi=90); plt.close(fig); written.append(name)
    chains = {}
    for r in rows(os.path.join(src, 'ib3_lateral_chains.csv')):
        chains.setdefault((r['sample'], r['model']), []).append(r)
    for (sample, model), rs in chains.items():
        fig, ax = plt.subplots(figsize=(5, 5))
        pts = {int(r['i']): (float(r['x']), float(r['y']), float(r['z'])) for r in rs if r['kind'] == 'chain'}
        par = {int(r['i']): int(r['parent']) for r in rs if r['kind'] == 'chain'}
        chain_lines(ax, pts, par, 'tab:blue', 'chains', plane=(0, 2))
        for r in rs:
            if r['kind'] == 'sphere':
                ax.add_patch(plt.Circle((float(r['x']), float(r['z'])), float(r['r']), fill=False, color='tab:red', label='sphere'))
        ax.set_aspect('equal'); ax.set_xlabel('x'); ax.set_ylabel('z'); ax.set_title(f'{sample} ({model}), top view at the worst tick'); ax.legend()
        name = 'ib3_top_' + safe(sample) + '_' + safe(model) + '.png'
        fig.tight_layout(); fig.savefig(os.path.join(out, name), dpi=90); plt.close(fig); written.append(name)

    # IB4: the strands at rest and in the side wind (side view)
    w = {}
    for r in rows(os.path.join(src, 'ib4_wind_chains.csv')):
        w.setdefault((r['sample'], r['model']), []).append(r)
    if w:
        fig, ax = plt.subplots(figsize=(5, 6))
        for (sample, model), rs in w.items():
            pts = {int(r['i']): (float(r['x']), float(r['y']), float(r['z'])) for r in rs}
            par = {int(r['i']): int(r['parent']) for r in rs}
            chain_lines(ax, pts, par, 'tab:grey' if model == 'rest' else 'tab:blue', model, plane=(0, 1))
        ax.set_aspect('equal'); ax.set_xlabel('x (the wind blows toward +x)'); ax.set_ylabel('y'); ax.set_title('side wind 30 units/s, K 15'); ax.legend()
        name = 'ib4_wind.png'
        fig.tight_layout(); fig.savefig(os.path.join(out, name), dpi=90); plt.close(fig); written.append(name)

    # IB5: the chain half-way through each sweep with the capsule's outline (top view)
    s = {}
    for r in rows(os.path.join(src, 'ib5_sweeps.csv')):
        s.setdefault((r['sample'], r['v']), []).append(r)
    for (sample, v), rs in s.items():
        fig, ax = plt.subplots(figsize=(5, 5))
        pts = {int(r['i']): (float(r['x']), float(r['y']), float(r['z'])) for r in rs}
        par = {int(r['i']): int(r['parent']) for r in rs}
        chain_lines(ax, pts, par, 'tab:blue', 'chain', plane=(0, 2))
        r0 = rs[0]
        a = (float(r0['ax']), float(r0['az'])); b = (float(r0['bx']), float(r0['bz']))
        rad = 0.5
        ax.add_patch(plt.Circle(a, rad, fill=False, color='tab:red'))
        ax.add_patch(plt.Circle(b, rad, fill=False, color='tab:red'))
        ax.plot([a[0], b[0]], [a[1] + rad, b[1] + rad], color='tab:red', label='capsule')
        ax.plot([a[0], b[0]], [a[1] - rad, b[1] - rad], color='tab:red')
        ax.set_aspect('equal'); ax.set_xlabel('x'); ax.set_ylabel('z'); ax.set_title(f'sweep {v} units/s: {sample}'); ax.legend()
        name = 'ib5_' + safe(sample) + '_v' + safe(v) + '.png'
        fig.tight_layout(); fig.savefig(os.path.join(out, name), dpi=90); plt.close(fig); written.append(name)

    for n in written:
        print(n)


if __name__ == '__main__':
    main()
