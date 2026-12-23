#!/usr/bin/env python3
"""Build the table of where each journal entry is printed in the known journal PDFs (docs/journal.md, "The entry from the PDF").

    python3 tools/scripts/journal_pages.py [--work DIR] [--check DIR] [--only NAME …] [--write]

Reads the PDFs in docs/manuals/ (private; needs pdftotext, pdftoppm, numpy, Pillow), finds the headings ("Journal Entry
n", "Tavern Tale n", "Proclamation N") in the text layer, puts them in reading order (four columns to a two-page scan),
adds what it has not found (journal_pages.json beside this script), and cuts
each entry from its heading to the next one, over columns and pages, each piece trimmed to the ink. `--check DIR` draws
the pieces over the pages for a look by eye. `--write` writes src/GoldBox.Client/Paper/JournalPages.json: page sizes (the
fingerprint a PDF is recognised by), entry numbers and rectangles in points from the page's top left; no text.
`--work DIR` keeps the page pictures between runs.
"""
from __future__ import annotations

import argparse
import functools
import html
import json
import re
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

REPO = Path(__file__).resolve().parents[2]
MANUALS = REPO / "docs" / "manuals"
OUT = REPO / "src" / "GoldBox.Client" / "Paper" / "JournalPages.json"
DPI = 100

# Beside this script: per PDF its sections (kind, pages, numbers) and what the text layer has wrong: "add" (page, column
# from 0, y, number), "set" and "drop" (a heading at "page.column.y"), "stop" (where the last one ends), "top" and "foot"
# (points over and under the print on every page), "tops",
# "bottoms" and "ends" (a column's first, a column's or an entry's last row, above something else printed or written there), "pieces" (given whole).
BOOKS = json.loads((Path(__file__).with_suffix(".json")).read_text(encoding="utf-8"))


def lines(pdf: Path, work: Path, name: str):
    """Per page: (width, height, [(x0, y0, x1, y1, text)])."""
    f = work / f"{name}.html"
    if not f.exists():
        subprocess.run(["pdftotext", "-cropbox", "-bbox-layout", str(pdf), str(f)], check=True)
    pages = []
    for pg in f.read_text(encoding="utf-8").split("<page ")[1:]:
        w, h = (float(v) for v in re.findall(r'(?:width|height)="([\d.]+)"', pg)[:2])
        out = []
        for attr, body in re.findall(r"<line ([^>]*)>(.*?)</line>", pg, re.S):
            box = [float(v) for v in re.findall(r'"(-?[\d.]+)"', attr)]
            text = " ".join(html.unescape(t) for t in re.findall(r"<word[^>]*>(.*?)</word>", body))
            out.append((*box, text))
        pages.append((w, h, out))
    return pages


HEAD = {
    "entry": re.compile(r"(?i)^.{0,7}?j\s*[o0]\s*[uv]\s?\S?\s?\S{0,4}\s*\S?\s*'?\s*en[tlm]\S*\s*([\dlOI ]*)\W*$|^.{0,8}OURNAL ENTRY\s*(\d+)$|^ENTRY\s?(\d+)$"),
    "tale": re.compile(r"(?i)^.{0,7}?\s*'?tavern\s*'?tale\s+([\dlO ]+)\W*$|^\W*tale\s+([\dlO ]+)\s?[:;.]|^.{0,7}?avern\s+\S{0,3}\s?\S?a\Se\s+(\d[\d ]*)$"),
}


def columns(w: float, page_lines) -> list[tuple[float, float]]:
    """The four columns' x ranges on a two-page scan."""
    starts = []
    for lo, hi in ((0, .17), (.22, .42), (.5, .67), (.70, .92)):
        xs = sorted(l[0] for l in page_lines if lo * w <= l[0] < hi * w and l[2] - l[0] > .12 * w)
        starts.append(xs[len(xs) // 5] if len(xs) >= 4 else None)
    ref = (.018, .255, .522, .758)
    starts = [s if s is not None else r * w for s, r in zip(starts, ref)]
    ends = [starts[1] - 4, w / 2 + (starts[2] - w / 2) / 2 - 4, starts[3] - 4, w]
    return [(max(0, s - 8), e) for s, e in zip(starts, ends)]


@functools.lru_cache(maxsize=6)
def picture(pdf: Path, work: Path, name: str, page: int) -> Image.Image:
    f = work / f"{name}-{page}.png"
    if not f.exists():
        subprocess.run(["pdftoppm", "-cropbox", "-r", str(DPI), "-gray", "-png", "-singlefile", "-f", str(page), "-l", str(page),
                        str(pdf), str(work / "part")], check=True)
        (work / "part.png").rename(f)
    return Image.open(f).convert("L")


def ink_bottom(img: np.ndarray, x0: float, y0: float, x1: float, y1: float) -> float | None:
    """The last row with print in the box (points), or None when it is blank: specks, the fold's shadow and marks thinner
    than a line of print are not counted."""
    k = DPI / 72
    a = img[int(y0 * k):int(y1 * k), int((x0 + 8) * k):int((x1 - 12) * k)]
    if a.size == 0:
        return None
    dark = (a < np.median(a) - 70).sum(axis=1) >= 4
    edges = np.flatnonzero(np.diff(np.concatenate(([0], dark.astype(int), [0]))))
    runs = [(s, e) for s, e in zip(edges[::2], edges[1::2]) if e - s >= 5]  # a line of print is 7 rows or more
    return y0 + runs[-1][1] / k + 4 if runs else None


def ink_top(img: np.ndarray, x0: float, y0: float, x1: float, y1: float) -> float:
    k = DPI / 72
    a = img[int(y0 * k):int(y1 * k), int((x0 + 8) * k):int((x1 - 12) * k)]
    rows = np.flatnonzero((a < np.median(a) - 70).sum(axis=1) >= 4)
    return max(y0, y0 + rows[0] / k - 5) if len(rows) else y0


def gap(img: np.ndarray, x0: float, y: float, x1: float) -> float:
    """The blank row above a heading whose print starts within a few points of y (a tick drawn over the box may leave no
    row quite blank: then the emptiest)."""
    k = DPI / 72
    a = img[:, int((x0 + 8) * k):int((x1 - 12) * k)]
    dark = (a < np.median(a) - 70).sum(axis=1)
    rows = range(int((y + 2) * k), max(4, int((y - 14) * k)), -1)
    for r in rows:
        if (dark[r - 4:r] < 3).all():
            return (r - 2) / k
    near = [r for r in rows if r <= (y + 1) * k and r >= (y - 7) * k]
    return (min(near, key=lambda r: (dark[r - 2:r + 1].sum(), -r)) - .5) / k if near else y


def build(name: str, book: dict, work: Path, check: Path | None):
    pdf = MANUALS / book["file"]
    pages = lines(pdf, work, name)
    problems = []
    entries: dict[str, dict[str, list]] = {}
    drawn: dict[int, list] = {}
    for sec in book["sections"]:
        kind = sec["kind"]
        first, last = sec["pages"]
        numbers = sec["numbers"] if len(sec["numbers"]) != 2 else list(range(sec["numbers"][0], sec["numbers"][1] + 1))
        numbers = [n for n in numbers if n not in sec.get("missing", [])]
        cols = {p: columns(pages[p - 1][0], pages[p - 1][2]) for p in range(first, last + 1)}
        found = [(p, c, float(y), n) for p, c, y, n in sec.get("add", [])]
        for p in range(first, last + 1):
            for x0, y0, x1, y1, text in pages[p - 1][2]:
                m = HEAD[kind].match(text) if kind in HEAD else None
                if not m or len(text) > (60 if kind == "tale" else 34) or re.search(r"(?i)entri", text):
                    continue
                c = max((i for i, (a, _) in enumerate(cols[p]) if x0 + 12 >= a), default=0)
                at = f"{p}.{c}.{y0:.0f}"
                if at in sec.get("drop", []):
                    continue
                raw = next((g for g in m.groups() if g), "").replace(" ", "").replace("l", "1").replace("I", "1").replace("O", "0")
                n = sec.get("set", {}).get(at) or (int(raw) if raw.isdigit() else 0)
                if n not in numbers:
                    problems.append(f"{kind} heading {n} at {at}: not one of the section's")
                found.append((p, c, y0, n))
        found.sort()
        seen = [n for *_, n in found]
        problems += [f"{kind} {n}: found {seen.count(n)} times" for n in numbers if seen.count(n) != 1]
        if seen != sorted(seen):
            problems.append(f"{kind}: not in the order of their numbers: " + " ".join(f"{a}>{b}" for a, b in zip(seen, seen[1:]) if a > b))
        if "--headings" in sys.argv:
            continue
        found = [(p, c, gap(np.asarray(picture(pdf, work, name, p)), cols[p][c][0], y, cols[p][c][1]), n) for p, c, y, n in found]
        stop = sec.get("stop")  # [page, column, y]: where the last one ends
        starts = [(p, c, y) for p, c, y, _ in found] + [tuple(stop) if stop else (last, 4, 0)]
        table = entries.setdefault(kind, {})
        for i, n in enumerate(seen):
            (p, c, y), end = starts[i], starts[i + 1]
            pieces = []
            top = max(0, y - 1)
            while p <= last and (p, c, top) < end:
                x0, x1 = cols[p][c]
                bottom = pages[p - 1][1] - sec.get("foot", 22)
                if (p, c) == end[:2]:
                    bottom = end[2] + .5
                bottom = min(bottom, sec.get("bottoms", {}).get(f"{p}.{c}", bottom), sec.get("ends", {}).get(str(n), bottom))
                b = ink_bottom(np.asarray(picture(pdf, work, name, p)), x0, top, x1, bottom)
                if b is not None:
                    if pieces:  # a column gone on in starts at its print
                        top = ink_top(np.asarray(picture(pdf, work, name, p)), x0, top, x1, b)
                    pieces.append([p, round(x0), round(top), round(x1), round(min(b, bottom))])
                if sec.get("span") is False:
                    break
                c += 1
                if c == 4:
                    p, c = p + 1, 0
                top = sec.get("tops", {}).get(f"{p}.{c}", sec.get("top", 8))
            table[str(n)] = pieces
        table.update(sec.get("pieces", {}))
        for n in numbers:
            for piece in table.get(str(n), []):
                drawn.setdefault(piece[0], []).append((kind[0].upper() + str(n), piece))
    if check:
        for p, boxes in sorted(drawn.items()):
            img = picture(pdf, work, name, p).convert("RGB")
            d = ImageDraw.Draw(img)
            k = DPI / 72
            for i, (label, (_, x0, y0, x1, y1)) in enumerate(boxes):
                colour = ["red", "blue", "green", "magenta"][sum(map(ord, label)) % 4]
                d.rectangle([x0 * k + 1, y0 * k + 1, x1 * k - 2, y1 * k - 1], outline=colour, width=2)
                d.text((x1 * k - 60, y0 * k + 2), label, fill=colour, font_size=20)
            img.save(check / f"{name}-{p:02}.png")
    return {"game": book["game"], "pages": [[round(w, 1), round(h, 1)] for w, h, _ in pages], "items": entries}, problems


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--work")
    ap.add_argument("--check")
    ap.add_argument("--only", nargs="*")
    ap.add_argument("--write", action="store_true")
    ap.add_argument("--headings", action="store_true", help="only find the headings (no page pictures)")
    ap.add_argument("-v", action="store_true", help="list every heading found")
    args = ap.parse_args()
    with tempfile.TemporaryDirectory() as tmp:
        work = Path(args.work or tmp)
        books = {}
        for name, book in BOOKS.items():
            if args.only and name not in args.only:
                continue
            books[name], problems = build(name, book, work, Path(args.check) if args.check else None)
            print(name, {k: len(v) for k, v in books[name]["items"].items()})
            for p in problems:
                print("   ", p)
        compare(books)
        if args.write and not args.only:
            rows = ",\n".join(f' {json.dumps(n)}: ' + json.dumps(b, separators=(",", ":")) for n, b in books.items())
            OUT.write_text("{\n" + rows + "\n}\n", encoding="utf-8")
    return 0


def compare(books: dict) -> None:
    """The booklet and the 1994 reprint have the same type: an entry whose height differs between them is worth a look."""
    for a, b in ((a, b) for a in books for b in books if a < b and books[a]["game"] == books[b]["game"]):
        for kind, table in books[a]["items"].items():
            for n, pieces in table.items():
                other = books[b]["items"].get(kind, {}).get(n, [])
                ha, hb = (sum(q[4] - q[2] for q in ps) for ps in (pieces, other))
                if abs(ha - hb) > 14 or len(pieces) != len(other):
                    print(f"    {a} / {b} {kind} {n}: heights {ha} / {hb}, pieces {len(pieces)} / {len(other)}")


if __name__ == "__main__":
    sys.exit(main())
