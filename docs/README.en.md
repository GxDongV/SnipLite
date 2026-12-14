<p align="center">
  <img src="../logo/SnipLite.png" width="64" height="64" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">An open-source Windows screenshot tool. Press F1 to capture and F3 to pin.</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/stargazers"><img src="https://img.shields.io/github/stars/GxDongV/SnipLite?style=flat&amp;color=E59B18" alt="GitHub stars"></a>
  <a href="https://github.com/GxDongV/SnipLite/forks"><img src="https://img.shields.io/github/forks/GxDongV/SnipLite?style=flat&amp;color=596CCB" alt="GitHub forks"></a>
  <a href="https://github.com/GxDongV/SnipLite/releases"><img src="https://img.shields.io/github/downloads/GxDongV/SnipLite/total?color=009B76" alt="GitHub release asset downloads"></a>
</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>Download for Windows x64</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://qm.qq.com/q/BTsJrR0pl">QQ group 1136072662</a> · <a href="https://github.com/GxDongV/SnipLite/issues">Report an issue</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · **English** · [繁體中文](README.zh-TW.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Español](README.es.md)
<!-- languages:end -->

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="360" alt="Star history">
    </picture>
  </a>
</p>

## Features

- **Smart selection** — Detect windows and controls. Scroll to expand or shrink the selection.
- **AI translation** (`Ctrl+Alt+T`) — Translate a page in context, read in place or compare paragraphs. Local models supported.
- **Scrolling capture** — Stitch a page or document as it scrolls and preview the result.
- **[Screen recording](https://github.com/GxDongV/SnipLite-ScreenRecorder)** — Install the recorder plugin to capture a region as MP4 or GIF.
- **Annotate and pin** — Add arrows, text or mosaic blur. Pin the result and adjust zoom and opacity.
- **Local OCR** — Select and copy Chinese or English text from a capture. Read QR codes too.

## Preview

| Annotation | Recording | Scrolling capture |
| :---: | :---: | :---: |
| [![Annotation](images/sniplite-annotation-en-US.png)](images/sniplite-annotation-en-US.png) | [![Recording](images/sniplite-recording.png)](images/sniplite-recording.png) | [![Scrolling capture](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

## Shortcuts

| `F1`　Capture | `F3`　Pin |
| :--- | :--- |
| `Ctrl+C`　Copy image | `Ctrl+S`　Save as |
| `Ctrl+Alt+O`　Recognize text | `Ctrl+Alt+Q`　Scan QR |

Choose from eight interface languages in Preferences → General → Display language. Install Screen Recorder under Plugins → Discover plugins.

### Capture and pin

Press `F1`, click a highlighted window or drag to select a region. Add annotations, then press `F3` or `Ctrl+T` to pin the result above other windows.

### Set an exact size

Click the width × height label beside the selection. Enter `1280` and `720` pixels for a 16:9 capture, then confirm. Click the label again to resize.

### Work with pins

Press `F3` after copying an image or text. Hidden pins are restored first. Scroll to zoom, hold `Ctrl` while scrolling to change opacity, and press `Ctrl+0` to reset the size.

## Discussion and feedback

Join the [SnipLite QQ group (1136072662)](https://qm.qq.com/q/BTsJrR0pl) to share tips and discuss ideas.

Report bugs or suggest features on [GitHub Issues](https://github.com/GxDongV/SnipLite/issues). Include the SnipLite and Windows versions, display scaling, steps to reproduce and relevant logs. Crop screenshots to the affected area.

## License and acknowledgments

From v0.4.0, the app and bundled Scroll Capture source use [MPL-2.0](../LICENSE). The plugin SDK, examples and project code released through v0.3.40 retain the [MIT License](../LICENSE-MIT). See [license scope](../NOTICE) and [brand guidelines](../TRADEMARK.md).

[ZXing.Net](https://github.com/micjahn/ZXing.Net) decodes QR codes and barcodes. Enhanced OCR uses [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) and PP-OCRv6 Small. See [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) for dependency notices.
