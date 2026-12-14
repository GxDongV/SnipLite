<p align="center">
  <img src="../logo/SnipLite.png" width="88" height="88" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><img src="https://img.shields.io/github/v/release/GxDongV/SnipLite?color=1764DD" alt="GitHub release"></a>
  <a href="https://github.com/GxDongV/SnipLite/stargazers"><img src="https://img.shields.io/github/stars/GxDongV/SnipLite?style=flat&amp;color=E59B18" alt="GitHub stars"></a>
  <a href="https://github.com/GxDongV/SnipLite/forks"><img src="https://img.shields.io/github/forks/GxDongV/SnipLite?style=flat&amp;color=596CCB" alt="GitHub forks"></a>
  <a href="https://github.com/GxDongV/SnipLite/releases"><img src="https://img.shields.io/github/downloads/GxDongV/SnipLite/total?color=009B76" alt="GitHub release asset downloads"></a>
</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>Download for Windows x64</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://github.com/GxDongV/SnipLite/issues">Report an issue</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · **English** · [繁體中文](README.zh-TW.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Español](README.es.md)
<!-- languages:end -->

Press **F1** to capture and **F3** to pin.

## AI screenshot translation · v0.4.0 preview

AI translation and the **Ctrl + Alt + T** shortcut are in development and are not included in v0.3.40.

Reading a settings screen? Translations appear over the original controls. Hold the in-place button to peek at the original, then release it to see the translation. Add arrows or step numbers and share the annotated result.

- **Read in context.** Local OCR extracts the text. A single model request includes the full selection and numbered paragraphs. SnipLite matches the results back to their original positions.
- **Compare a long capture.** Hover over a paragraph to highlight its location in the image. Copy the original, translation or both. Switching views reuses the result.
- **Choose where text goes.** In **Preferences → General → Translation service**, set up a provider such as DeepSeek or OpenAI, a compatible endpoint, or a local model via Ollama or LM Studio. Test the model and save it. Cloud services receive extracted text, segment IDs and languages. Images and coordinates stay local. Tests and translations may incur charges.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/sniplite-translation-pairs-dark.png">
  <img src="images/sniplite-translation-pairs.png" alt="Comparison panel with English and Chinese paragraphs and three copy options" width="900">
</picture>

## Preview

### Capture and annotate

Annotation example with rectangles, ellipses, arrows, pen, highlighter, editable text and pixel mosaic, using the current application's toolbar and drawing tools.

![SnipLite screenshot annotation in English](images/sniplite-annotation-en-US.png)

### Preferences

Preferences in English, rendered from the current application in light mode.

![SnipLite preferences in English](images/sniplite-preferences-en-US.png)

## Features

- **Scrolling screenshots:** press F1, select the content, and choose the scrolling screenshot icon. The bundled plugin scrolls and stitches the capture, then opens a preview for cropping, saving, copying, or pinning.
- **Screen recording:** install Screen Recorder from **Preferences → Plugins → Discover plugins**, then select a region with F1 and choose Record from the screenshot toolbar. Export MP4, GIF, APNG, or animated WebP.
- **Local OCR:** recognize everyday Chinese / English text offline and select words directly on the capture to copy them.
- **QR codes and barcodes:** results appear below the toolbar, with a copy button.
- **Screenshot translation:** overlay translated text on the original regions. Switch the provider and language pair, swap languages, retry, or toggle the original without leaving the capture.
- **Editable annotations:** rectangles, ellipses, arrow styles, pen, translucent highlighter, pixel mosaic and eraser. Re-edit text, change its font and size, move and resize it, undo and redo.
- **Pinned images:** always-on-top references, zoom, opacity, thumbnails, groups, hide / restore and click-through. Pin clipboard images or render clipboard text as an image.
- **Precise selection:** detect windows and accessible UI elements, select by click or drag, use the fullscreen crosshair and pixel magnifier, and copy RGB / HEX colors.
- **Eight interface languages:** follow the Windows display language by default or choose a language manually. Light / dark themes follow Windows too.

## Memory usage

Measured on December 11, 2026 with SnipLite 0.3.36 (Windows x64 portable) and Screen Recorder 0.5.15 enabled. The test PC ran Windows 11 Pro build 26300 with an Intel Core i7-14700K, 32 GiB RAM, and one 3840 × 2160 display at 150% scaling.

| Scenario | Workload | Median working set | Highest sampled working set |
| --- | --- | ---: | ---: |
| Tray idle | Running in the notification area with no windows open | 63.4 MiB | 63.5 MiB |
| Screen recording | 1280 × 720 at 20 fps, MP4 (H.264), Windows Graphics Capture, animated test pattern | 418.3 MiB | 419.5 MiB |
| Screenshot editing | 1280 × 720 selection with one rectangle annotation added per second | 211.0 MiB | 213.6 MiB |

The working set measures resident system memory for `SnipLite.exe`. Each scenario ran three times in fresh processes. After a 5-second warm-up, each run sampled memory once per second for 10 seconds. The table summarizes all 30 samples per scenario.

## Download and run

Get a Windows x64 package from [Releases](https://github.com/GxDongV/SnipLite/releases).

| Package | Usage |
| --- | --- |
| `single.exe` | Run the single executable |
| `setup.exe` | Install with a wizard, Start menu shortcut and uninstaller |
| `portable.zip` | Extract the entire archive, then run `SnipLite.exe` |

All three include the .NET runtime. The single-file version extracts native dependencies when needed. The application runs in the system tray; right-click its icon for preferences and exit. The current project targets Windows 10 2004 / build 19041 or later; runtime and system component compatibility also applies.

## Plugins

All three packages include Scroll Capture and enable it by default. See the [bundled plugin manifest](https://github.com/GxDongV/SnipLite/blob/main/src/SnipLite.ScrollCapture/plugin.json) for the version shipped with this source tree.

- **Install or update.** In **Preferences → Plugins**, choose **Import plugin…** for a downloaded `.snipplugin` file or **Download plugin…** for an HTTPS package URL. Enable newly installed plugins from the list. Restart SnipLite to apply an update.
- **Manage.** In **Installed plugins**, use the switch to enable or disable a plugin. Choose **Uninstall plugin** at the right end of its row and confirm. For an updated Scroll Capture installation, choose **Restore bundled version** to roll back. Uninstall, update and restore take effect on restart and keep plugin settings and hotkeys.
- **Browse in the app.** Open **Preferences → Plugins → Discover plugins** to browse, install or update plugins from the official catalog.

### Official plugin list

| Category | Plugin | Version | Requires SnipLite | Download |
| --- | --- | --- | --- | --- |
| Capture | Scroll Capture | [Bundled version](https://github.com/GxDongV/SnipLite/blob/main/src/SnipLite.ScrollCapture/plugin.json) | 0.3.16 or later | [Plugin catalog](https://github.com/GxDongV/SnipLite-Plugin-Catalog/tree/main/plugins/capture/scroll-capture) |
| Capture | [Screen Recorder](https://github.com/GxDongV/SnipLite-ScreenRecorder) | [Latest release](https://github.com/GxDongV/SnipLite-ScreenRecorder/releases/latest) | Windows x64, see release notes | [Plugin catalog](https://github.com/GxDongV/SnipLite-Plugin-Catalog/tree/main/plugins/capture/screen-recorder) |

[Official plugin catalog](https://github.com/GxDongV/SnipLite-Plugin-Catalog) · [Plugin integration specification (Simplified Chinese)](PLUGIN_DEVELOPMENT.zh-CN.md)

## Default controls

| Control | Action |
| --- | --- |
| `F1` | Start capture |
| `F3` | Pin the current selection; otherwise pin clipboard content or restore a pin |
| `Ctrl+Alt+O` | Select a region, recognize and copy text |
| `Ctrl+Alt+Q` | Select a region and scan QR / barcodes |
| Click highlighted region / drag | Automatic / custom selection |
| Right-click / `Esc` | Cancel or leave the active recognition mode |
| `Alt` / `C` | Magnifier / copy color at pointer |
| `Enter` / `Ctrl+C` | Confirm / copy capture |
| `Ctrl+S` / `Ctrl+T` | Save as / pin selection |
| `Ctrl+Z` / `Ctrl+Y` | Undo / redo |

### Select parent and child elements

Press `F1` and hover over an icon or control before making a selection. Scroll up to move to a parent element or down to move to a child under the pointer. Each notch moves one level. Click the highlighted area to select it. Hold `Alt` while scrolling to adjust the magnifier zoom.

In **Preferences → Capture**, enable **Detect UI elements** under **Behavior** and leave **Disable capture wheel** off under **Keys**.

## OCR, translation and pinning

Click **OCR** after selecting a region. Drag over the recognized text, use `Ctrl+A` to select all, then `Ctrl+C` to copy. Recognition status appears below the toolbar; `Esc` returns to annotation without discarding the capture.

Click **Translate** to select a service, language pair and view. In-place mode exports the translation with your annotations. Comparison mode exports the annotated original.

Press **F3** to pin a selection. Drag to move it, scroll to zoom, hold `Ctrl` while scrolling to change opacity, or press `Ctrl+0` to reset the size. Right-click for groups, thumbnails and click-through.

## Interface language

Open **Preferences → General → Display language**. Choose Follow system, English, 简体中文, 繁體中文, 日本語, 한국어, Français, Deutsch or Español. Changes apply immediately; existing captures, annotations and recognition content are retained.

New settings follow the Windows **display language**, not regional formatting. Unsupported languages fall back to English; existing saved language choices are preserved. All interface resources are bundled and work offline. Interface language, OCR language and translation languages are independent. An eight-language interface does not imply eight-language support in the enhanced OCR model.

## Translation and privacy

OCR, QR decoding and image processing run locally. Enhanced OCR models ship with the application.
Bing web translation is the default. Google and Bing web endpoints require no user API key but can change or be rate-limited. MyMemory also supports anonymous usage, with service quotas and an explicit source language. Microsoft Azure requires your own Translator key and, where applicable, region; credentials are encrypted for the current Windows user. Service availability and fees depend on the provider and account.

## Settings and data

Settings are saved immediately. Configure hotkeys, fonts, accent, capture behavior, pinned images and output in Preferences. Help links directly to this repository, issues and licenses.

| Data | Default location / behavior |
| --- | --- |
| Settings | `%APPDATA%\SnipLite\settings.json`; can be relocated in Preferences |
| Application log | `%LOCALAPPDATA%\SnipLite\app.log`; configurable log level |
| Crash log | `%TEMP%\SnipLite\error.log` |
| Images | Copy or save manually; optional automatic saving |
| Capture / pin history | Current session only |

## Feedback and license

Report issues through [GitHub Issues](https://github.com/GxDongV/SnipLite/issues), including the app version, Windows version, display scaling and reproduction steps. Feedback on translations is welcome too.

The current public release uses the [MIT License](../LICENSE).

Local OCR uses [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) / PP-OCRv6 Small. QR / barcode decoding uses [ZXing.Net](https://github.com/micjahn/ZXing.Net). See [third-party notices](../THIRD_PARTY_NOTICES.md). SnipLite is not affiliated with Snipaste.

## Star history

<a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="680" alt="GxDongV/SnipLite · Star history">
  </picture>
</a>
