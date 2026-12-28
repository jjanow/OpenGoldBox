#!/usr/bin/env python3
"""Build a player download of OpenGoldBox for one platform (used by the release script).

    python3 tools/scripts/package_release.py --rid linux-x64 --version 1.0.0 [--out dist]

Publishes the Client self-contained (no .NET install needed) for the runtime id (`win-x64`, `linux-x64`, `osx-x64`,
`osx-arm64`) and packs it:

- Windows: `OpenGoldBox-<version>-win-x64.zip`, a folder `OpenGoldBox/` with `GoldBox.Client.exe`;
- Linux:   `OpenGoldBox-<version>-linux-x64.tar.gz`, a folder `OpenGoldBox/` with `GoldBox.Client` (executable);
- macOS:   `OpenGoldBox-<version>-osx-<arch>.tar.gz`, an `OpenGoldBox.app` bundle, signed ad hoc (Apple silicon refuses unsigned programs) with
           `codesign` on a Mac and with `rcodesign` elsewhere (github.com/indygreg/apple-platform-rs, 0.29.0).
           `Contents/MacOS/` holds only the program and `Contents/Resources/app/` all else: whatever lies beside the
           program must be signed code, which .NET's .dll and .json files are not, and only a Mac can sign them there.

The archive names are the ones the self-updater looks for (`Updates/UpdateService.IsAssetFor`, `AppVersion.PlatformId`).
No game data is in the build: the Client imports the player's own copy on first start. Prints the archive's path.
The unpacked build stays in `<out>/work-<rid>/` (the script deletes nothing; `--out` must not hold a `work-<rid>`
folder yet). Adapted from OpenPhantasie's script of the same name.
"""
from __future__ import annotations

import argparse
import platform
import plistlib
import shutil
import subprocess
import sys
import tarfile
import zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
CLIENT = REPO / "src" / "GoldBox.Client" / "GoldBox.Client.csproj"
PROGRAM = "GoldBox.Client"
RIDS = {"win-x64", "win-arm64", "linux-x64", "linux-arm64", "osx-x64", "osx-arm64"}
DOCS = ["LICENSE", "THIRD-PARTY-NOTICES.md", "README.md"]

INFO_PLIST = """<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>OpenGoldBox</string>
  <key>CFBundleDisplayName</key><string>OpenGoldBox</string>
  <key>CFBundleIdentifier</key><string>io.github.jjanow.opengoldbox</string>
  <key>CFBundleExecutable</key><string>{program}</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>{version}</string>
  <key>CFBundleVersion</key><string>{version}</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
"""


def run(cmd: list[str]) -> None:
    print("+", " ".join(cmd), flush=True)
    subprocess.run(cmd, check=True)


def point_to_library(program: Path, library: str) -> None:
    """Has the starter look for the program's library elsewhere. .NET leaves 1,024 bytes for this path in it."""
    room = 1024
    data, built = program.read_bytes(), f"{PROGRAM}.dll".encode()
    at, new = data.find(built), library.encode()
    if data.count(built) != 1 or any(data[at + len(built):at + len(new) + 1]) or len(new) >= room:
        raise SystemExit(f"{program}: the place of the library's path is not as expected")
    program.write_bytes(data[:at] + new + data[at + len(new):])


def sign(app: Path, program: Path) -> None:
    """Signs every native file ad hoc and then the bundle, and checks that the bundle's list has every file."""
    signer = (["codesign", "--force", "--sign", "-"] if platform.system() == "Darwin"
              else [shutil.which("rcodesign") or "", "sign"])
    if not signer[0]:
        raise SystemExit("rcodesign is needed to sign a Mac download here: github.com/indygreg/apple-platform-rs")
    resources = app / "Contents" / "Resources"
    machine_code = (b"\xcf\xfa\xed\xfe", b"\xca\xfe\xba\xbe")
    for native in sorted(f for f in resources.rglob("*") if f.is_file()):
        with native.open("rb") as file:
            if file.read(4) in machine_code:
                run([*signer, str(native)])
    run([*signer, str(app)])
    listed = plistlib.loads((app / "Contents" / "_CodeSignature" / "CodeResources").read_bytes())["files2"]
    missing = [f for f in resources.rglob("*") if f.is_file() and f.relative_to(app / "Contents").as_posix() not in listed]
    if missing or [f for f in program.parent.iterdir() if f != program]:
        raise SystemExit(f"not covered by the signature: {missing or program.parent}")


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--rid", required=True, choices=sorted(RIDS))
    ap.add_argument("--version", required=True,
                    help="1.2.3 for a release; anything with a '-' (0.0.0-ci.N) never updates itself")
    ap.add_argument("--repository", default="jjanow/OpenGoldBox",
                    help="the GitHub repository the self-updater asks for releases (owner/name)")
    ap.add_argument("--out", default="dist")
    args = ap.parse_args()

    out = Path(args.out).resolve()
    work = out / f"work-{args.rid}"
    if work.exists():
        raise SystemExit(f"{work} exists: pick an empty --out (this script never deletes)")
    mac = args.rid.startswith("osx")
    win = args.rid.startswith("win")
    root_name = "OpenGoldBox.app" if mac else "OpenGoldBox"
    contents = work / root_name / "Contents"
    publish = contents / "Resources" / "app" if mac else work / root_name

    run(["dotnet", "publish", str(CLIENT), "-c", "Release", "-r", args.rid, "--self-contained", "true",
         f"-p:Version={args.version}", f"-p:UpdateRepository={args.repository}", "-p:DebugType=none", "-o", str(publish)])

    program = publish / (PROGRAM + (".exe" if win else ""))
    if mac:
        program = contents / "MacOS" / PROGRAM
        program.parent.mkdir(parents=True, exist_ok=True)
        (publish / PROGRAM).rename(program)
        point_to_library(program, f"../Resources/app/{PROGRAM}.dll")

    docs_root = publish if not mac else contents / "Resources"
    docs_root.mkdir(parents=True, exist_ok=True)
    for name in DOCS:
        src = REPO / name
        if not src.exists():
            src = REPO / "tools" / "public" / name
        if src.exists():
            shutil.copy2(src, docs_root / name)

    if mac:
        plist = INFO_PLIST.format(program=PROGRAM, version=args.version.split("-")[0])
        (contents / "Info.plist").write_text(plist, encoding="utf-8")
    if not win:
        program.chmod(program.stat().st_mode | 0o111)
    if mac:
        sign(work / root_name, program)

    out.mkdir(parents=True, exist_ok=True)
    stem = f"OpenGoldBox-{args.version}-{args.rid}"
    if win:
        archive = out / f"{stem}.zip"
        with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as z:
            for f in sorted((work / root_name).rglob("*")):
                z.write(f, f.relative_to(work).as_posix())
    elif platform.system() == "Darwin":
        # The system's tar keeps the extended attributes, where codesign puts the signatures of files that are no programs.
        archive = out / f"{stem}.tar.gz"
        run(["tar", "-czf", str(archive), "-C", str(work), root_name])
    else:
        archive = out / f"{stem}.tar.gz"

        def clean(info: tarfile.TarInfo) -> tarfile.TarInfo:
            info.uid = info.gid = 0
            info.uname = info.gname = ""
            return info

        with tarfile.open(archive, "w:gz") as t:
            t.add(work / root_name, arcname=root_name, filter=clean)
    print(archive)
    return 0


if __name__ == "__main__":
    sys.exit(main())
