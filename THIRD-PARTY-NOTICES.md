# Third-party notices

Clickable is licensed under the MIT License (see [LICENSE](LICENSE)). The published application includes the
following third-party components. Versions are pinned in [Directory.Packages.props](Directory.Packages.props).

| Component | Version | Used for | License | Source |
|---|---|---|---|---|
| NAudio.Wasapi | 3.3.0 | Windows audio output (WASAPI) and device notifications | MIT | https://github.com/naudio/NAudio |
| NAudio.Core | 3.3.0 (dependency of NAudio.Wasapi) | Audio format types | MIT | https://github.com/naudio/NAudio |
| System.Numerics.Tensors | 9.0.0 (dependency of NAudio.Core) | Numeric helpers used by NAudio | MIT | https://github.com/dotnet/runtime |
| .NET 10 runtime, WPF and Windows Forms | 10.0.x (bundled in the self-contained build) | Application runtime and user interface | MIT | https://github.com/dotnet/runtime, https://github.com/dotnet/wpf, https://github.com/dotnet/winforms |

Build- and test-only tools that are **not** shipped with the application: xUnit (Apache-2.0),
Microsoft.NET.Test.Sdk (MIT), and Inno Setup (Inno Setup License) for building the installer.

Sounds and icons are original; see [docs/ASSETS.md](docs/ASSETS.md).

---

## NAudio — MIT License

Copyright 2020 Mark Heath

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
documentation files (the "Software"), to deal in the Software without restriction, including without limitation
the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and
to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of
the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO
THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF
CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS
IN THE SOFTWARE.

## .NET (runtime, WPF, Windows Forms, System.Numerics.Tensors) — MIT License

Copyright (c) .NET Foundation and Contributors

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
documentation files (the "Software"), to deal in the Software without restriction, including without limitation
the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and
to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of
the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO
THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF
CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS
IN THE SOFTWARE.

The self-contained .NET runtime also contains components under other permissive licenses; the full list is in
the `THIRD-PARTY-NOTICES.TXT` file of the .NET runtime repository: https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT
