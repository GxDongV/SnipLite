<p align="center">
  <img src="../logo/SnipLite.png" width="64" height="64" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Open-Source-Tool für Windows. Mit F1 aufnehmen, mit F3 anheften.</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/stargazers"><img src="https://img.shields.io/github/stars/GxDongV/SnipLite?style=flat&amp;color=E59B18" alt="GitHub stars"></a>
  <a href="https://github.com/GxDongV/SnipLite/forks"><img src="https://img.shields.io/github/forks/GxDongV/SnipLite?style=flat&amp;color=596CCB" alt="GitHub forks"></a>
  <a href="https://github.com/GxDongV/SnipLite/releases"><img src="https://img.shields.io/github/downloads/GxDongV/SnipLite/total?color=009B76" alt="GitHub release asset downloads"></a>
</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>Download für Windows x64</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://qm.qq.com/q/BTsJrR0pl">QQ-Gruppe 1136072662</a> · <a href="https://github.com/GxDongV/SnipLite/issues">Fehler melden</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · [English](README.en.md) · [繁體中文](README.zh-TW.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [Français](README.fr.md) · **Deutsch** · [Español](README.es.md)
<!-- languages:end -->

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="360" alt="Entwicklung der Sterne">
    </picture>
  </a>
</p>

## Funktionen

- **Intelligente Auswahl** — Fenster und Bedienelemente erkennen und den Bereich per Mausrad anpassen.
- **KI-Übersetzung** (`Ctrl+Alt+T`) — Die ganze Seite im Kontext übersetzen und im Bild oder absatzweise vergleichen. Auch mit lokalen Modellen.
- **Scrollaufnahme** — Lange Seiten automatisch zusammenfügen und das Ergebnis direkt prüfen.
- **[Bildschirmvideo](https://github.com/GxDongV/SnipLite-ScreenRecorder)** — Mit dem Aufnahme-Plugin einen Bereich als MP4 oder GIF aufzeichnen.
- **Markieren und anheften** — Pfeile, Text und Mosaik hinzufügen. Zoom und Deckkraft angehefteter Bilder anpassen.
- **Lokale OCR** — Chinesischen oder englischen Text aus Bildern kopieren und QR-Codes lesen.

## Vorschau

| Markierungen | Bildschirmvideo | Scrollaufnahme |
| :---: | :---: | :---: |
| [![Markierungen](images/sniplite-annotation-de.png)](images/sniplite-annotation-de.png) | [![Bildschirmvideo](images/sniplite-recording.png)](images/sniplite-recording.png) | [![Scrollaufnahme](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

## Tastenkürzel

| `F1`　Aufnehmen | `F3`　Anheften |
| :--- | :--- |
| `Ctrl+C`　Bild kopieren | `Ctrl+S`　Speichern unter |
| `Ctrl+Alt+O`　Text erkennen | `Ctrl+Alt+Q`　QR-Code lesen |

Unter Einstellungen → Allgemein stehen acht Sprachen zur Wahl. Das Aufnahme-Plugin ist im Plugin-Katalog verfügbar.

### Aufnehmen und anheften

Drücken Sie `F1`. Klicken Sie auf ein markiertes Fenster oder ziehen Sie einen Bereich auf. Fügen Sie Anmerkungen hinzu und heften Sie das Bild mit `F3` oder `Ctrl+T` an.

### Genaue Größe festlegen

Klicken Sie neben der Auswahl auf „Breite × Höhe“. Geben Sie für eine Aufnahme im Format 16:9 die Pixelwerte `1280` und `720` ein und bestätigen Sie. Auch eine bestehende Auswahl lässt sich so anpassen.

### Angeheftete Bilder

Kopieren Sie Text oder ein Bild und drücken Sie `F3`. Ausgeblendete Bilder werden zuerst wieder angezeigt. Das Mausrad ändert den Zoom, mit `Ctrl` die Deckkraft. `Ctrl+0` stellt die Originalgröße wieder her.

## Diskussion und Feedback

Tauschen Sie Tipps und Ideen in der [SnipLite-QQ-Gruppe (1136072662)](https://qm.qq.com/q/BTsJrR0pl) aus.

Bitte melden Sie Fehler und Wünsche über [GitHub Issues](https://github.com/GxDongV/SnipLite/issues). Geben Sie die SnipLite- und Windows-Version, die Anzeigeskalierung, die Schritte zum Nachstellen und relevante Protokolle an. Ein Bildausschnitt genügt.

## Lizenz und Danksagung

Ab v0.4.0 gilt die [MPL-2.0](../LICENSE) für den Quellcode der Anwendung und des mitgelieferten Scrollaufnahme-Plugins. Das Plugin-SDK, die Beispiele und der Projektcode bis einschließlich v0.3.40 bleiben unter [MIT](../LICENSE-MIT). Siehe [Geltungsbereich](../NOTICE) und [Markenrichtlinien](../TRADEMARK.md).

SnipLite nutzt [ZXing.Net](https://github.com/micjahn/ZXing.Net) für QR- und Barcodes sowie [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) und PP-OCRv6 Small für die erweiterte OCR. Hinweise zu Abhängigkeiten finden Sie in [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md).
