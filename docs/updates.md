# Updates

The Client updates itself from the GitHub releases of OpenGoldBox. This is ours: no original game has anything like
it, and it never touches game files, saves or settings. Ported from OpenPhantasie's updater.

## For players

- **CHECK UPDATES AT START** (OPTIONS → GENERAL, on by default): at each start the Client asks GitHub for the latest
  release. If it is newer and has a download for this system, the update screen opens over whatever is in front. It
  shows the new version's release notes (PgUp / PgDn, LB / RB, the wheel or a click on MORE page them) and two
  choices: **UPDATE NOW** and **LATER**. Nothing changes unless the player picks UPDATE NOW. A failed check (no
  connection, GitHub down) says nothing.
- **UPDATE NOW** (OPTIONS → GENERAL, shows the running version): checks at once and opens the same screen. It also
  says when the Client is up to date, when the new release has no download for this system, or when the build is the
  player's own (below).
- UPDATE NOW downloads the archive for this system, puts it over the install and asks for a key (or click) to start
  the new version. The game restarts, so a game in progress should be saved first (the screen says so). If anything
  fails, every file is put back as it was and the screen says why, with the releases page for a manual download.
- An install the Client cannot write to (for example under Program Files or a read-only `/Applications`) cannot
  update itself: the screen says so; download the new version by hand.

## How it works

- `Updates/AppVersion.cs`: the running version from the assembly's informational version. A release build gets it
  from the tag (`package_release.py --version 1.2.3` → `-p:Version=1.2.3`); a local build is `0.0.0-dev` (the csproj's
  default) and **never** checks or updates. A version with a `-` suffix (`0.0.0-ci.N`, test builds)
  doesn't either. The release source is the `UpdateRepository` assembly metadata (`jjanow/OpenGoldBox`, or
  `package_release.py --repository`). The platform id is `win-x64`, `linux-x64`, `osx-x64` or `osx-arm64`.
- `Updates/UpdateService.cs`: `GET https://api.github.com/repos/{repository}/releases/latest` (no sign-in). The tag
  (`v1.2.3`) is compared with the running version; the download is the asset named
  `OpenGoldBox-<version>-<platform>.zip` (Windows) or `.tar.gz` (Linux, macOS), the names `package_release.py` makes.
  The download's size is checked against the release's.
- `Updates/UpdateInstaller.cs`: the install root is the program's folder, or on macOS the `.app` bundle around
  `Contents/MacOS/` (the program alone) and `Contents/Resources/app/` (all its other files; up to 8.0.2 they lay beside the
  program, and the first start after an update from there deletes the copies left behind). The archive is unpacked into `<root>/.update/new`; the folder in it that holds the program at the
  same relative path is the new build. Each file is moved over the install; a file it replaces is first renamed to
  `<name>.update-old` (a running program's files can be renamed on Windows, not deleted). All or nothing: on a failure
  the moved files are taken back out and the old ones restored. Files the new build does not have are left alone.
  `.tar.gz` keeps the program's executable bit.
- At each start a release build deletes the `*.update-old` files and the `.update` folder a finished update left.
- `Screens/UpdateScreen.cs`: the screen (keyboard, mouse, pad). After the install it starts the program again
  (`Program.cs` `Restart`: the same command line; the main menu's picks use `RestartInto`) and closes this one.

## Testing

`UpdateTests` covers the version parsing, the release check, the download, the installer (zip with a top folder,
`.tar.gz` app bundle, a failure halfway, the clean-up), the screen and the OPTIONS rows.

End to end: `GOLDBOX_UPDATE_API=http://127.0.0.1:PORT` points the check at a local stand-in for the GitHub API
that serves a release JSON and its archive. A 1.0.0 build was packaged, started on Xvfb, offered 1.0.1, downloaded and
installed it, and restarted into 1.0.1, which cleaned up the old files and found itself up to date. Done for the
Linux build natively and the Windows build under Wine 10.
