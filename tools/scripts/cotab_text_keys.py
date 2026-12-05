#!/usr/bin/env python3
"""PoR's text keys against Curse's catalogue: which are paired, which are not.

Reads the two catalogues' key lists from the C# sources (PorTextCatalog.cs, CotabTextCatalog.cs; keys only, no
text) and prints the counts and the PoR keys Curse's catalogue lacks, grouped by family. With the two game folders
it also prints, for each unpaired key, how many times PoR's bytes occur in Curse's GAME.OVR (0 = no such string in
Curse's program; the text itself is not printed unless --text is given).

  cotab_text_keys.py [--por DIR --cotab DIR] [--text]

docs/re/cotab-program-tables.md §1 holds the result.
"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
KEY = re.compile(r'\["([A-Za-z]+\.[A-Za-z0-9.]+)"\]\s*=\s*(0x[0-9A-Fa-f]+)')


def keys(path, section):
    """The ["Key"] = 0x… entries of the dictionary named `section` (Overlay or Image) in a catalogue source."""
    src = open(path, encoding="utf-8").read()
    m = re.search(r'IReadOnlyDictionary<string, int> %s\b[^{;]*\{(.*?)\n    \}' % section, src, re.S)
    return {k: int(v, 16) for k, v in KEY.findall(m.group(1))} if m else {}


def find(folder, name):
    for f in os.listdir(folder):
        if f.lower() == name.lower():
            return os.path.join(folder, f)
    return None


def pascal(data, off):
    n = data[off]
    return data[off:off + 1 + n]


def opt(argv, name):
    return argv[argv.index(name) + 1] if name in argv else None


def main(argv):
    por_src = os.path.join(ROOT, "src/GoldBox.Data/Por/PorTextCatalog.cs")
    cotab_src = os.path.join(ROOT, "src/GoldBox.Data/Cotab/CotabTextCatalog.cs")
    por_ovr, por_img = keys(por_src, "Overlay"), keys(por_src, "Image")
    cotab = keys(cotab_src, "Overlay")
    por = dict(por_ovr)
    por.update(por_img)
    paired = sorted(k for k in por if k in cotab)
    missing = sorted(k for k in por if k not in cotab)
    own = sorted(k for k in cotab if k not in por)
    print("PoR keys %d (overlay %d, image %d); Curse overlay keys %d: %d paired with PoR's, %d of Curse's own; %d PoR keys unpaired"
          % (len(por), len(por_ovr), len(por_img), len(cotab), len(paired), len(own), len(missing)))
    counts = {}
    por_dir, cotab_dir = opt(argv, "--por"), opt(argv, "--cotab")
    texts = {}
    if por_dir and cotab_dir:
        po = open(find(por_dir, "GAME.OVR"), "rb").read()
        co = open(find(cotab_dir, "GAME.OVR"), "rb").read()
        for k in missing:
            if k in por_ovr:
                s = pascal(po, por_ovr[k])
                counts[k] = co.count(s) if len(s) > 1 else -1
                texts[k] = s[1:].decode("latin1")
    families = {}
    for k in missing:
        families.setdefault(re.sub(r'\d+$', '', k).split(".")[0] + "." + re.sub(r'[\d.]+$', '', k.split(".", 1)[1])[:0], []).append(k)
    for fam in sorted(families):
        print("%s (%d)" % (fam.rstrip("."), len(families[fam])))
        for k in families[fam]:
            extra = ""
            if k in counts:
                extra = "  empty in PoR" if counts[k] < 0 else "  PoR's bytes in Curse's GAME.OVR: %d" % counts[k]
                if "--text" in argv:
                    extra += "  %r" % texts[k]
            elif k in por_img:
                extra = "  (PoR START.EXE string)"
            print("  %s%s" % (k, extra))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
