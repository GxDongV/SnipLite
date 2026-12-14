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
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>Download für Windows x64</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://github.com/GxDongV/SnipLite/issues">Fehler melden</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · [English](README.en.md) · [繁體中文](README.zh-TW.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [Français](README.fr.md) · **Deutsch** · [Español](README.es.md)
<!-- languages:end -->

Wählen Sie mit **F1** einen Bereich aus und heften Sie das Bild mit **F3** im Vordergrund an. Direkt in der Auswahl können Sie Anmerkungen hinzufügen, Text kopieren oder übersetzen und QR-Codes lesen.

**KI-Übersetzung · Vorschau auf v0.4.0** — Wählen Sie mit **Ctrl + Alt + T** einen Bereich aus. Das Modell erhält den gesamten erkannten Text in einer Anfrage. Wechseln Sie ohne neue Anfrage zwischen der Übersetzung im Bild und der zweisprachigen Ansicht. Zeigen Sie auf einen Absatz, um ihn im Bild zu finden. Zur Auswahl stehen unter anderem DeepSeek, OpenAI und lokale Modelle über Ollama oder LM Studio.

## Vorschau

### Aufnehmen und markieren

Beispiel mit der Werkzeugleiste und den Zeichenwerkzeugen der aktuellen Anwendung: Rechtecke, Ellipsen, Pfeile, Stift, Textmarker, bearbeitbarer Text und Pixelmosaik.

![SnipLite-Aufnahme mit Anmerkungen auf Deutsch](images/sniplite-annotation-de.png)

### Einstellungen

Einstellungen der aktuellen Anwendung auf Deutsch im hellen Design.

![SnipLite-Einstellungen auf Deutsch](images/sniplite-preferences-de.png)

## Funktionen

- Automatische Erkennung von Fenstern und zugänglichen UI-Elementen; Auswahl per Klick oder Ziehen.
- Rechtecke, Ellipsen, Pfeile, Stift, Textmarker, Pixelmosaik und Radierer. Text lässt sich erneut bearbeiten, verschieben und skalieren.
- Lokale OCR mit SimdPaddleOCR + PP-OCRv6 Small für alltägliche chinesische und englische Texte.
- Erkannten Text direkt auf dem Screenshot auswählen und kopieren. QR- und Barcode-Ergebnisse erscheinen unter der Werkzeugleiste.
- Übersetzungen an der Position des Originaltexts einblenden. Dienst, Sprachrichtung und Originalansicht lassen sich wechseln.
- Bilder im Vordergrund anheften, zoomen, Transparenz ändern, gruppieren, verkleinern, ausblenden und wiederherstellen; Mausklicks können durchgereicht werden.
- Pixellupe, bildschirmweites Fadenkreuz, RGB-/HEX-Farbwerte sowie helle und dunkle Windows-Designs.

## Download

Ein Windows-x64-Paket unter [Releases](https://github.com/GxDongV/SnipLite/releases) auswählen.

| Datei | Verwendung |
| --- | --- |
| `single.exe` | Ausführbare Datei direkt starten |
| `setup.exe` | Mit dem Installationsassistenten installieren |
| `portable.zip` | Vollständig entpacken und `SnipLite.exe` starten |

Alle drei enthalten die .NET-Laufzeit. Die Anwendung läuft im Infobereich; ein Rechtsklick öffnet die Einstellungen oder beendet sie. Das Projekt zielt auf Windows 10 2004 / Build 19041 und neuer. Die Anforderungen der Laufzeit und Systemkomponenten gelten zusätzlich.

## Standardbedienung

| Taste | Aktion |
| --- | --- |
| `F1` | Screenshot starten |
| `F3` | Auswahl anheften; sonst Zwischenablage verwenden oder ein Bild wiederherstellen |
| `Ctrl+Alt+O` / `Ctrl+Alt+Q` | Bereich für OCR / QR-Erkennung auswählen |
| `Alt` / `C` | Lupe / Farbe am Mauszeiger kopieren |
| `Enter` / `Ctrl+C` | Bestätigen / kopieren |
| `Ctrl+S` / `Ctrl+T` | Speichern unter / anheften |
| Rechtsklick / `Esc` | Abbrechen oder Erkennungsmodus verlassen |

## OCR, Übersetzung und angeheftete Bilder

Bereich auswählen, **OCR** anklicken und den erkannten Text durch Ziehen markieren. `Ctrl+A` wählt alles aus, `Ctrl+C` kopiert und `Esc` führt zur Bearbeitung zurück. QR-Ergebnisse erscheinen in der unteren Zeile mit einer Kopierschaltfläche rechts.

Die eingeblendete Übersetzung wird mit den Anmerkungen exportiert. In der Vergleichsansicht wird das markierte Original exportiert.

Mit `F3` wird die Auswahl angeheftet. Angeheftete Bilder lassen sich ziehen, mit dem Mausrad zoomen und mit `Ctrl` + Mausrad transparenter machen. `Ctrl+0` stellt die Originalgröße wieder her. Das Kontextmenü bietet Gruppen, Miniaturen und das Durchreichen von Mausklicks.

## Oberflächensprache

Beim ersten Start verwendet SnipLite die Windows-Anzeigesprache. Unter **Einstellungen → Allgemein → Anzeigesprache** stehen die automatische Auswahl und acht Sprachen bereit. Änderungen wirken sofort; Bilder, Anmerkungen und Erkennungsergebnisse bleiben erhalten. Nicht unterstützte Sprachen verwenden Englisch. Bereits gespeicherte Sprachoptionen bleiben bestehen.

Alle Sprachressourcen sind enthalten und offline verfügbar. Oberflächensprache, OCR-Sprache und Übersetzungssprachen sind unabhängig voneinander. Die deutsche Oberfläche erweitert nicht die Sprachen des verbesserten OCR-Modells.

## Übersetzung und Daten

OCR, QR-Erkennung und Bildverarbeitung laufen lokal. Beim Übersetzen wird nur der erkannte Text an den gewählten Dienst gesendet, kein Screenshot. Voreingestellt sind Bing und Englisch → vereinfachtes Chinesisch. Google, MyMemory und Microsoft Azure stehen ebenfalls zur Verfügung. Azure benötigt einen eigenen API-Schlüssel; für andere Dienste können Kontingente und Änderungen gelten.

Einstellungen liegen unter `%APPDATA%\SnipLite\settings.json`. Der Verlauf von Screenshots und angehefteten Bildern besteht nur während der aktuellen Sitzung.

## Rückmeldungen und Lizenz

Probleme und Vorschläge können über [GitHub Issues](https://github.com/GxDongV/SnipLite/issues) gemeldet werden. Bitte App- und Windows-Version, Anzeigeskalierung und Schritte zur Reproduktion angeben.

[MIT](../LICENSE) · [Drittanbieter-Lizenzen](../THIRD_PARTY_NOTICES.md)

OCR nutzt SimdPaddleOCR / PP-OCRv6 Small; die Code-Erkennung nutzt ZXing.Net. SnipLite ist nicht mit Snipaste verbunden.

## Entwicklung der Sterne

<a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="680" alt="GxDongV/SnipLite · Entwicklung der Sterne">
  </picture>
</a>
