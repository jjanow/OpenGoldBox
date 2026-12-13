#!/usr/bin/env python3
"""Pools of Darkness v1.10: capture VACE's intro or ending in DOSBox-X and compare it with the timing model
(docs/re/pod-vace.md section 6; the C# model is GoldBox.Core's PodVacePlayer, this file's `timeline` its Python twin).

Usage (inputs are untrusted data: run it from outside the game folder):
    pod_vace_capture.py run GAMEDIR WORKDIR NAME SOUND SECONDS [CYCLES]   capture on Xvfb :67 (VACE_DISPLAY overrides)
    pod_vace_capture.py fit AVI GAMEDIR NAME SOUND                       pictures equal, tick phase, offset, deviations
    pod_vace_capture.py fixture AVI GAMEDIR NAME SOUND CYCLES            one run of vace_dosbox.json (times only)

NAME is INTRO or FINAL, SOUND 0 or 1. `run` copies VACE's files into WORKDIR/game (a scratch folder of the caller's),
writes MODE13.COM (mode 13h), WAIT5.COM (five seconds on the BIOS clock), FLUSH.COM (INT 21h AX=0C00h) and RUN.BAT
(`MODE13`, `WAIT5`, `FLUSH`, `VACE 4 NAME 1 SOUND`: VideoFlag 1, so no mode change splits the capture), starts
DOSBox-X with tools/scripts/dosbox_xvfb.sh (`[render] scaler=none doublescan=false`: the capture is 320 x 200 at
70.086 frames a second; sound on adds OPL2 to the run's null sink), presses F12+I during the wait (the capture's
start), F12+I again after SECONDS and stops the emulator. Keys never reach VACE (the intro would end at its op 13).
`DX-CAPTURE /V` and captures across a mode change crashed DOSBox-X 2026.01.02.

`fit` and `fixture` read the AVI with ffmpeg, turn every frame to 6-bit levels and find, for each model picture (the
screen and DAC after each frame, levels v << 2 | v >> 4), its first captured appearance; the capture-to-model offset
is the median difference over the frames after the first; `fit` also tries 56 tick phases.
"""
import json
import math
import os
import pickle
import shutil
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pod_vace_oracle as V  # noqa: E402

PIT = 1193182
FPS = 2190197 / 31250  # the capture's frame rate (mode 13h)
RETRACE = 25175000 / (800 * 449)
SCRIPTS = os.path.dirname(os.path.abspath(__file__))


def timeline(game, name, sound, phi=0.0):
    """PodVacePlayer's events in Python: (time, 'frame', n, screen, palette) and (time, 'fade', M, waits, end)."""
    T = (16384 if sound else 65536) / PIT
    acf = open(os.path.join(game, name + '.ACF'), 'rb').read()
    bma = open(os.path.join(game, name + '.BMA'), 'rb').read()
    flat = [p for _, fr in V.sequences(bma) for p in fr]
    last_frame = len(flat) - 1
    pal, scr = [(0, 0, 0)] * 256, bytearray(64000)
    t, last, delay, fi, i, ev = 0.0, 0, 0, 0, 0, []

    def tick(s):
        return math.floor((s + phi) / T + 1e-9)

    def at(k):
        return k * T - phi

    def retrace(s):
        return (math.floor(s * RETRACE + 1e-9) + 1) / RETRACE
    while i < len(acf):
        n, op = acf[i], acf[i + 1]
        w = [acf[i + 2 + k] | acf[i + 3 + k] << 8 for k in range(0, n - 2, 2)]
        i += n
        if op == 0:
            delay = (0x105 if sound else 0x3E) // w[0]
        elif op == 2:
            pal[w[0] >> 8] = (w[0] & 0xFF, w[1] >> 8, w[1] & 0xFF)
        elif op == 3 and fi <= last_frame:
            if fi > 0:
                t = max(t, at(last + delay))
            last = tick(t)
            V.draw(bma, flat[fi], scr)
            ev.append((t, 'frame', fi, bytes(scr), list(pal)))
            if fi == last_frame:
                t = max(t, at(last + delay))
            fi += 1
        elif op == 11:
            t = max(t, at(last + delay))
            used = sorted(set(scr), reverse=True)
            waits = 1 + sum(1 for k in range(len(used)) if k % 32 < 16) if used else 0
            m = max(abs(pal[c][j] - pal[0][j]) for c in used for j in range(3)) if used else 0
            start = t
            for _ in range(waits + m):
                t = retrace(t)
            ev.append((start, 'fade', m, waits, t))
            scr = bytearray(64000)
        elif op == 1:
            ev.append((t, 'end'))
            break
    return ev


def run(game, work, name, sound, seconds, cycles=100000):
    g = os.path.join(work, 'game')
    os.makedirs(g, exist_ok=True)
    for f in ('VACE.EXE', 'VGA.DRV', name + '.ACF', name + '.BMA', 'P1.SMS', 'P3.SMS', 'SOUND.COM'):
        src = next(os.path.join(game, x) for x in os.listdir(game) if x.upper() == f)
        shutil.copyfile(src, os.path.join(g, f))
    open(os.path.join(g, 'MODE13.COM'), 'wb').write(bytes.fromhex('b81300cd10c3'))
    open(os.path.join(g, 'WAIT5.COM'), 'wb').write(bytes.fromhex('b400cd1a89d383c35ab400cd1a39da72f8c3'))
    open(os.path.join(g, 'FLUSH.COM'), 'wb').write(bytes.fromhex('b8000ccd21c3'))
    open(os.path.join(g, 'RUN.BAT'), 'wb').write(b'@echo off\r\nMODE13\r\nWAIT5\r\nFLUSH\r\nVACE 4 %1 1 %2\r\n')
    cap = os.path.join(work, 'cap-%s-%d-%d' % (name, sound, cycles))
    os.makedirs(cap, exist_ok=True)
    disp = os.environ.get('VACE_DISPLAY', ':67')
    extra = '[dosbox]\nshow recorded filename=false\ncaptures=%s\n[render]\nscaler=none\ndoublescan=false\n' % cap
    if sound:
        extra += '[mixer]\nnosound=false\nrate=49716\n[sblaster]\nsbtype=none\noplmode=opl2\n'
    env = dict(os.environ, OUT=os.path.join(work, 'dbx'), DEADLINE=str(int(seconds) + 60), CYCLES=str(cycles),
               CONF_EXTRA=extra)
    xvfb = os.path.join(SCRIPTS, 'dosbox_xvfb.sh')
    subprocess.run([xvfb, 'start', disp, g, 'RUN %s %d' % (name, sound)], env=env, check=True, stdout=subprocess.DEVNULL)
    xenv = dict(os.environ, DISPLAY=disp)

    def f12_i():
        for args in (['keydown', 'F12'], ['key', 'i'], ['keyup', 'F12']):
            subprocess.run(['xdotool'] + args, env=xenv, check=True)
            time.sleep(0.15)
    try:
        time.sleep(3)
        w = subprocess.run(['xdotool', 'search', '--onlyvisible', '--name', 'DOSBox'], env=xenv, capture_output=True,
                           text=True).stdout.split()[0]
        subprocess.run(['xdotool', 'windowfocus', '--sync', w], env=xenv)
        f12_i()
        time.sleep(6 + seconds)
        f12_i()
        time.sleep(2)
    finally:
        subprocess.run([xvfb, 'stop', disp], env=env)
    print(cap)


def captured(avi):
    cache = avi + '.caps'
    if os.path.exists(cache):
        return pickle.load(open(cache, 'rb'))
    p = subprocess.Popen(['ffmpeg', '-loglevel', 'error', '-i', avi, '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'],
                         stdout=subprocess.PIPE)
    caps, prev, k = [], None, 0
    while True:
        b = p.stdout.read(192000)
        if len(b) < 192000:
            break
        img = bytes(x >> 2 for x in b)
        if img != prev:
            caps.append((k, img))
            prev = img
        k += 1
    pickle.dump(caps, open(cache, 'wb'))
    return caps


def first_seen(caps, ev):
    first = {}
    for e in ev:
        if e[1] == 'frame':
            first.setdefault(b''.join(bytes(e[4][c]) for c in e[3]), (e[2], e[0]))
    got, rest = {}, []
    for k, img in caps:
        if img in first:
            f, mt = first[img]
            got.setdefault(f, (k / FPS, mt))
        else:
            rest.append(k)
    return got, rest, len(first)


def fit(avi, game, name, sound):
    caps = captured(avi)
    T = (16384 if sound else 65536) / PIT
    best = None
    for i in range(56):
        got, _, n = first_seen(caps, timeline(game, name, sound, i * T / 56))
        res = [(t - mt, f) for f, (t, mt) in got.items() if f > 0]
        off = sorted(r for r, _ in res)[len(res) // 2]
        dev = sorted((f, round((r - off) * 1000)) for r, f in res)
        m = max(abs(d) for _, d in dev)
        if best is None or m < best[0]:
            best = (m, i * T / 56, off, dev, len(got), n)
    m, phi, off, dev, ng, nf = best
    print('%s sound %d: pictures matched %d of %d, phase %.4f s, offset %.3f s, max |dev| %d ms' % (name, sound, ng, nf, phi, off, m))
    print(' '.join('%d:%d' % fd for fd in dev))


def fixture(avi, game, name, sound, cycles):
    got, rest, _ = first_seen(captured(avi), timeline(game, name, sound))
    runs = []
    for k in rest:
        if runs and k - runs[-1][1] <= 1:
            runs[-1][1] = k
            runs[-1][2] += 1
        else:
            runs.append([k, k, 1])
    print(json.dumps({'name': name, 'sound': sound, 'cycles': cycles, 'fps': FPS,
                      'frames': {str(f): round(t, 4) for f, (t, _) in sorted(got.items())},
                      'fades': [[round(a / FPS, 4), round(b / FPS, 4), n] for a, b, n in runs if n >= 10]}))


if __name__ == '__main__':
    cmd, a = sys.argv[1], sys.argv[2:]
    if cmd == 'run':
        run(a[0], a[1], a[2], int(a[3]), float(a[4]), int(a[5]) if len(a) > 5 else 100000)
    elif cmd == 'fit':
        fit(a[0], a[1], a[2], int(a[3]))
    elif cmd == 'fixture':
        fixture(a[0], a[1], a[2], int(a[3]), int(a[4]))
