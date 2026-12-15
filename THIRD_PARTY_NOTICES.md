# Third-party notices

See [NOTICE](NOTICE) for the scope of [MPL-2.0](LICENSE) and the [MIT exceptions](LICENSE-MIT). Dependencies retain their own licenses.

## SimdPaddleOCR and PP-OCRv6 models

| Package | Version | License |
| --- | --- | --- |
| Sdcb.SimdPaddleOCR | 2.0.0 | Apache-2.0 |
| Sdcb.SimdPaddleOCR.ModelProvider | 1.0.0 | Apache-2.0 |
| Sdcb.SimdPaddleOCR.Models.ChineseV6Tiny (bundled) | 1.0.1 | Apache-2.0 |
| Sdcb.SimdPaddleOCR.Models.ChineseV6Small (enhanced installers or optional download) | 1.0.0 | Apache-2.0 |
| Sdcb.SimdPaddleOCR.Models.TextLineOrientation | 1.0.0 | Apache-2.0 |

Copyright (c) 2026 Sdcb.PaddleOCR contributors. The PP-OCRv6 Tiny and Small detection and recognition models, dictionaries and shared text-line orientation model originate from the PaddleOCR ecosystem. Copyright (c) 2016 PaddlePaddle Authors. All Rights Reserved.

- Upstream: https://github.com/sdcb/SimdPaddleOCR and https://github.com/PaddlePaddle/PaddleOCR
- License: [Apache License 2.0](licenses/SimdPaddleOCR-Apache-2.0.txt)
- Original model attribution and sources: [upstream third-party notices](licenses/SimdPaddleOCR-THIRD-PARTY-NOTICES.txt)

SnipLite runs OCR locally on the CPU. Tiny and the orientation model ship with the app. SnipLite distributes the unmodified detection model, recognition model and dictionary from the Small package in the enhanced installers and in a [separate ZIP](https://github.com/GxDongV/SnipLite/releases/tag/ocr-models-v1) for online or offline installation. OCR requires no external inference service or API key. PaddleOCR and PP-OCR names belong to their respective owners. SnipLite is not endorsed by them.

## ZXing.Net and Windows Compatibility bindings

| Package | Version | License |
| --- | --- | --- |
| ZXing.Net | 0.16.11 | Apache-2.0 |
| ZXing.Net.Bindings.Windows.Compatibility | 0.16.17 | Apache-2.0 |

Maintained by Michael Jahn and contributors. ZXing.Net is a port of the ZXing barcode library.

- Upstream: https://github.com/micjahn/ZXing.Net
- License text: [Apache License 2.0](licenses/ZXing-Apache-2.0.txt)

## AI translation clients

SnipLite uses the following [MIT-licensed client libraries](licenses/AI-clients-MIT.txt).

- [Microsoft.Extensions.AI.OpenAI and Microsoft.Extensions.AI.Abstractions](https://github.com/dotnet/extensions) 10.11.1
- [OpenAI .NET](https://github.com/openai/openai-dotnet) 2.14.0
- [System.ClientModel](https://github.com/Azure/azure-sdk-for-net) 1.15.0
- [Microsoft.Extensions dependencies and System.Memory.Data](https://github.com/dotnet/runtime) 10.0.9

## .NET and Windows components

SnipLite uses the .NET runtime, Windows desktop framework, and Windows accessibility APIs. Windows system components are provided by the operating system and are not included in this source repository.

.NET license and third-party notices are included under `licenses/dotnet/`. A self-contained publish also includes .NET runtime binaries; their original licensing terms continue to apply.

- .NET: https://github.com/dotnet/runtime
- Windows Forms: https://github.com/dotnet/winforms

## UI Automation COM declarations

`Interop.UIAutomationClient` 10.19041.0 provides the COM declarations used to query the operating system's UI Automation service for automatic capture targets. Copyright (c) 2019 Roman. Licensed under MIT. The UI Automation service itself is supplied by Windows.

- Upstream: https://github.com/FlaUI/UIAutomation-Interop
- License: [MIT License](licenses/UIAutomation-Interop-MIT.txt)

The application no longer uses Windows OCR, Windows SDK .NET projections, or the WPF automation client. The self-contained distribution retains the .NET and Windows Forms components required by its SDK dependency graph.

## Phosphor Icons

Mouse, pointer and Windows keycap artwork uses or adapts Phosphor Icons, copyright (c) 2023 Phosphor Icons, under the MIT License.

- Upstream: https://github.com/phosphor-icons/core/tree/2b75f3ad12b420c9504ef05df8d2564a28f8500e
- License: [MIT License](licenses/Phosphor-Icons-MIT.txt)

## Microsoft Fluent System Icons

The shared control glyphs use or adapt Microsoft Fluent System Icons 1.1.347 Regular, copyright (c) 2020 Microsoft Corporation, under the MIT License.

- Upstream: https://github.com/microsoft/fluentui-system-icons
- License: [MIT License](licenses/Fluent-System-Icons-MIT.txt)

## Windows installer

The setup executable is built with Inno Setup 6.7.4, copyright Jordan Russell and Martijn Laan. The compiler is a build tool and is not included in this source repository. Inno Setup's original installer notices are preserved.

- Upstream: https://jrsoftware.org/
- License: [Inno Setup License](licenses/Inno-Setup-LICENSE.txt)
