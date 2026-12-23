# Third-party software

OpenGoldBox's own code, documentation and its readable font are under the MIT licence (`LICENSE`). The source tree
contains three pieces of third-party code, the sound-chip cores below (the SID core, `Sid6581.cs`, is the project's
own); the packages after them are fetched by NuGet at build time, and the downloads redistribute the runtime ones.

## ymfm (the AdLib's YM3812 / OPL2 core)

`src/GoldBox.Core/Sound/Opl2.cs` is a C# port of the YM3812 parts of ymfm by Aaron Giles
(https://github.com/aaronsgiles/ymfm), under the BSD 3-Clause License:

```
BSD 3-Clause License

Copyright (c) 2021, Aaron Giles
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

3. Neither the name of the copyright holder nor the names of its
   contributors may be used to endorse or promote products derived from
   this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## MAME's SAA1099 (the Creative Music System's chip)

`src/GoldBox.Core/Sound/Saa1099.cs` is a C# port of MAME's Philips SAA1099 device (`src/devices/sound/saa1099.cpp`,
https://github.com/mamedev/mame) by Juergen Buchmueller and Manuel Abadia, under the BSD 3-Clause License:

```
BSD 3-Clause License

Copyright (c) Juergen Buchmueller, Manuel Abadia
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

3. Neither the name of the copyright holder nor the names of its
   contributors may be used to endorse or promote products derived from
   this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## MAME's AY-3-8910 family (the Covox Sound Master's AY-3-8930)

`src/GoldBox.Core/Sound/Ay8930.cs` is a C# port of the AY8930 expanded-mode tone and level parts of MAME's AY-3-8910
device (`src/devices/sound/ay8910.cpp`, https://github.com/mamedev/mame) by Couriersud, under the BSD 3-Clause
License:

```
BSD 3-Clause License

Copyright (c) Couriersud
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

3. Neither the name of the copyright holder nor the names of its
   contributors may be used to endorse or promote products derived from
   this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## NuGet packages

| Package | Used by | Licence |
|---|---|---|
| MonoGame.Framework.DesktopGL 3.8 | the Client (graphics, input, audio) | Microsoft Public License (MS-PL) |
| SDL2 (native library shipped inside MonoGame.Framework.DesktopGL) | window, input, gamepads | zlib licence |
| OpenAL Soft (native library shipped inside MonoGame.Framework.DesktopGL) | audio output | GNU LGPL 2.1 (dynamically linked) |
| NVorbis (a MonoGame dependency) | MonoGame's audio | MIT |
| PDFium (native library, from the bblanchon.PDFium packages) | draws the pages of the player's journal PDF | BSD-3-Clause / Apache License 2.0 (its text below) |
| .NET runtime (in the self-contained downloads) | everything | MIT |
| xunit, xunit.runner.visualstudio | tests only | Apache License 2.0 |
| Microsoft.NET.Test.Sdk | tests only | MIT |
| coverlet.collector | tests only | MIT |

MonoGame's MS-PL is not compatible with the GPL, which is why OpenGoldBox is MIT-licensed. When you redistribute a
build, keep the licence files of the packages above with it (MonoGame's NuGet packages include them).

PDFium's licence (its Apache part: https://www.apache.org/licenses/LICENSE-2.0). PDFium also holds FreeType, libjpeg-turbo,
Little CMS, OpenJPEG, Anti-Grain Geometry and zlib, each under its own permissive licence
(https://github.com/bblanchon/pdfium-binaries lists them):

```
Copyright 2014 The PDFium Authors

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

   * Redistributions of source code must retain the above copyright
notice, this list of conditions and the following disclaimer.
   * Redistributions in binary form must reproduce the above
copyright notice, this list of conditions and the following disclaimer
in the documentation and/or other materials provided with the
distribution.
   * Neither the name of Google Inc. nor the names of its
contributors may be used to endorse or promote products derived from
this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT
OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

The Gold Box games themselves (their programs, text, maps, pictures, music and sounds) are not part of this project.
The importer reads them from the player's own copy and keeps what it builds on the player's machine. The screenshots
in `docs/images/` show the Client drawing a player's own copy of Pool of Radiance.
