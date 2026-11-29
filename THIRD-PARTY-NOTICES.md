# Third-party software

OpenGoldBox's own code, documentation and its readable font are under the MIT licence (`LICENSE`). The source tree
contains no third-party code; the packages below are fetched by NuGet at build time, and the downloads redistribute
the runtime ones.

| Package | Used by | Licence |
|---|---|---|
| MonoGame.Framework.DesktopGL 3.8 | the Client (graphics, input, audio) | Microsoft Public License (MS-PL) |
| SDL2 (native library shipped inside MonoGame.Framework.DesktopGL) | window, input, gamepads | zlib licence |
| OpenAL Soft (native library shipped inside MonoGame.Framework.DesktopGL) | audio output | GNU LGPL 2.1 (dynamically linked) |
| NVorbis (a MonoGame dependency) | MonoGame's audio | MIT |
| .NET runtime (in the self-contained downloads) | everything | MIT |
| xunit, xunit.runner.visualstudio | tests only | Apache License 2.0 |
| Microsoft.NET.Test.Sdk | tests only | MIT |
| coverlet.collector | tests only | MIT |

MonoGame's MS-PL is not compatible with the GPL, which is why OpenGoldBox is MIT-licensed. When you redistribute a
build, keep the licence files of the packages above with it (MonoGame's NuGet packages include them).

The Gold Box games themselves (their programs, text, maps, pictures, music and sounds) are not part of this project.
The importer reads them from the player's own copy and keeps what it builds on the player's machine. The screenshots
in `docs/images/` show the Client drawing a player's own copy of Pool of Radiance.
