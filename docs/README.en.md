<p align="center">
  <img src="../logo/SnipLite.png" width="80" height="80" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">An open-source Windows screenshot tool. Press F1 to capture and F3 to pin.</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><img src="https://img.shields.io/github/v/release/GxDongV/SnipLite?color=1764dd" alt="SnipLite release"></a>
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
  <img src="images/demos/annotate-pin.gif" width="100%" alt="Number the steps, then press Ctrl+T to update the pinned image">
  <br>
  <em>Number the steps, then press Ctrl+T to update the pinned image</em>
</p>

## Quick start

1. [**Download for Windows x64**](https://github.com/GxDongV/SnipLite/releases/latest) · Choose <code>setup.exe</code> for everyday use. Installers with <code>enhanced</code> include enhanced OCR. Those with <code>offline</code> can install .NET without internet access. All four installers select the launch mode automatically. Use the shortcut or <code>SnipLite.exe</code> at the top of the installation folder.
2. Press <kbd>F1</kbd>, point at a window or control, scroll to adjust the selection and click to confirm. You can also drag to select a region.
3. Press <kbd>F3</kbd> to pin the selection. Click the pen in the upper-left corner to edit the pin.

Scrolling capture is built in. Install [Screen Recorder](https://github.com/GxDongV/SnipLite-ScreenRecorder) under Preferences → Plugins → Discover plugins.

## See it in action

<table>
  <tr>
    <td width="50%" valign="top"><strong>AI translation</strong> <kbd>Ctrl+Alt+T</kbd><br><br><a href="images/demos/translate.gif"><img src="images/demos/translate.gif" width="100%" alt="AI translation"></a><br>Read the translation in place or compare paragraphs side by side.</td>
    <td width="50%" valign="top"><strong>Two-way scrolling capture</strong> <kbd>F1</kbd> → Scroll Capture<br><br><a href="images/demos/scroll.gif"><img src="images/demos/scroll.gif" width="100%" alt="Two-way scrolling capture"></a><br>Start halfway down a page and scroll in either direction.</td>
  </tr>
  <tr>
    <td width="50%" valign="top"><strong>Local OCR</strong> <kbd>Ctrl+Alt+O</kbd><br><br><a href="images/demos/ocr.gif"><img src="images/demos/ocr.gif" width="100%" alt="Local OCR"></a><br>Select a region and drag over just the words you want to copy.</td>
    <td width="50%" valign="top"><strong>Recorder effects</strong> <kbd>F1</kbd> → Record<br><br><a href="images/demos/record.gif"><img src="images/demos/record.gif" width="100%" alt="Recorder effects"></a><br>Preview six pointer trails or import a GIF for clicks.</td>
  </tr>
</table>

<details>
<summary>View stills of annotation, recording and scrolling capture</summary>

| Annotation | Recording | Scrolling capture |
| :---: | :---: | :---: |
| [![Annotation](images/sniplite-annotation-en-US.png)](images/sniplite-annotation-en-US.png) | [![Recording](images/sniplite-recording.png)](images/sniplite-recording.png) | [![Scrolling capture](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

</details>

## Shortcuts

| `F1`　Capture | `F3`　Pin |
| :--- | :--- |
| `Ctrl+C`　Copy image | `Ctrl+S`　Save as |
| `Ctrl+Alt+O`　Recognize text | `Ctrl+Alt+Q`　Scan QR |

Choose from eight interface languages in Preferences → General → Display language.

If a hotkey is in use, select **Open settings** in the notification or go to **Preferences → Control → Global hotkeys**. Look for the exclamation mark next to the affected keys. Select **Change** to assign a different combination, or close the other app and select **Check again**. Other available hotkeys and the tray menu remain usable.

Go to **Preferences → Appearance → Shortcut hints** to hide all shortcut hints or just the capture hint bar or magnifier instructions. Turning hints back on restores your previous choices. Shortcuts and notifications have separate settings.

Under **Preferences → Appearance → Notifications**, turn off all pop-ups or mute individual categories. For example, you can hide successful copy and save messages while keeping errors and hotkey warnings. Your choices are remembered when notifications are off. Conflicts remain visible under **Control → Global hotkeys**.

### Transfer settings between PCs

On the first PC, choose **Preferences → General → Configuration and logs → Export settings**. Copy the JSON file to the other PC, choose **Import settings** and confirm. A complete `settings.json` from an earlier version also works. Settings take effect immediately. **Change location** moves the current settings file.

SnipLite backs up an existing valid settings file alongside the original with the suffix `.before-import.bak`. Startup settings stay local. If a save folder is unavailable, SnipLite keeps the folder on the destination PC. Capture history, plugin packages and translation keys stay on the original PC. Check personal paths before sharing the file.

### Annotate and share

After selecting a region, draw an arrow, press `N` to number steps or `T` to add text. Use the mosaic tool to obscure details. Press `Ctrl+C` to copy, `Ctrl+S` to save or `Ctrl+T` to pin.

Saving a capture with the toolbar, `Ctrl+S` or `Ctrl+Shift+S` closes the capture window by default. To keep editing, turn this off in Preferences → Capture → Behavior. Cancelling the save dialog or encountering a save error leaves your edits intact. Right-click to cancel a capture without opening a menu in the window underneath.

### Highlight text

Press `H` to open the highlighter in **Highlight text** mode. Once local OCR finishes, drag across the words to highlight them. You can select multiple lines in either direction, adjust the color and opacity, and undo each selection in one step. Use the brush or rectangle for text OCR misses.

### Set an exact size

Click the width × height label beside the selection. Enter `1280` and `720` pixels for a 16:9 capture, then confirm. Click the label again to resize.

### Work with pins

Press `F3` after copying an image or text. **Copy as path** in File Explorer produces a text pin with the original path. Hidden pins are restored first. Scroll to zoom, hold `Ctrl` while scrolling to change opacity, and press `Ctrl+0` to reset the size.

Right-click a pin and choose **Copy all text** below **Copy image**. The default shortcut is `Shift` + right-click. Text pins copy the original text. For images and edited pins, SnipLite uses OCR on the entire image. If it finds no text, the clipboard stays unchanged.

Drag any edge or corner to resize a pin proportionally. Click the pen to annotate or crop the pin while continuing to use other windows. With no tool selected, drag the image to move it with its toolbar. Drag the handle on the left of the toolbar to move it separately. Click the check mark next to Copy or press `Enter` or `Ctrl+T` to update the original pin in place.

Under Preferences → Appearance → Toolbar → Use in other tools, choose which image processing and export commands appear in both the pin editor and the image viewer. These switches are off by default and independent of the F1 toolbar. Scrolling capture stays on the capture toolbar.

### Find a previous capture

Right-click the tray icon and open Capture history. Filter by date to copy, pin, edit or save a capture again. SnipLite keeps the last 20 captures by default.

### Set up AI translation

Under Preferences → General, choose a translation service such as DeepSeek or OpenAI, or connect to Ollama or LM Studio locally. Press `Ctrl+Alt+T` and select a region. Hold the in-place translation button to see the original text and release it to return to the translation.

OCR runs locally. Cloud AI translation sends recognized text, language settings and paragraph IDs to the selected service. The screenshot stays on your computer.

## Discussion and feedback

Join the [SnipLite QQ group (1136072662)](https://qm.qq.com/q/BTsJrR0pl) to share tips and discuss ideas.

Report bugs or suggest features on [GitHub Issues](https://github.com/GxDongV/SnipLite/issues). Include the SnipLite and Windows versions, display scaling, steps to reproduce and relevant logs. Crop screenshots to the affected area.

If installation fails, select **Show setup log in folder** in the wizard or look in `%TEMP%` for a `Setup Log *.txt` file from the time of the failure. Check that it mentions SnipLite. For v0.4.5 and earlier, run the installer with `/LOG` to generate a log. Close the installer to finish writing the log. Remove usernames, private paths and sensitive command-line arguments before sharing it publicly.

## License and acknowledgments

From v0.4.0, the app and bundled Scroll Capture source use [MPL-2.0](../LICENSE). The plugin SDK, examples and project code released through v0.3.40 retain the [MIT License](../LICENSE-MIT). See [license scope](../NOTICE) and [brand guidelines](../TRADEMARK.md).

[ZXing.Net](https://github.com/micjahn/ZXing.Net) decodes QR codes and barcodes. Local OCR uses [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) and PP-OCRv6 Tiny. Enhanced installers also include Small. Other builds can download Small or import it offline. See [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) for dependency notices.

## Star history

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="100%" alt="Star history">
    </picture>
  </a>
</p>
