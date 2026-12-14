<p align="center">
  <img src="../logo/SnipLite.png" width="64" height="64" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Herramienta de captura de código abierto para Windows. F1 para capturar y F3 para fijar la imagen.</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/stargazers"><img src="https://img.shields.io/github/stars/GxDongV/SnipLite?style=flat&amp;color=E59B18" alt="GitHub stars"></a>
  <a href="https://github.com/GxDongV/SnipLite/forks"><img src="https://img.shields.io/github/forks/GxDongV/SnipLite?style=flat&amp;color=596CCB" alt="GitHub forks"></a>
  <a href="https://github.com/GxDongV/SnipLite/releases"><img src="https://img.shields.io/github/downloads/GxDongV/SnipLite/total?color=009B76" alt="GitHub release asset downloads"></a>
</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>Descargar para Windows x64</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://qm.qq.com/q/BTsJrR0pl">Grupo de QQ 1136072662</a> · <a href="https://github.com/GxDongV/SnipLite/issues">Informar de un problema</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · [English](README.en.md) · [繁體中文](README.zh-TW.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · **Español**
<!-- languages:end -->

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="360" alt="Evolución de las estrellas">
    </picture>
  </a>
</p>

## Funciones

- **Selección inteligente** — Detecta ventanas y controles. Ajusta la selección con la rueda del ratón.
- **Traducción con IA** (`Ctrl+Alt+T`) — Traduce con el contexto de toda la página y lee sobre la imagen o compara párrafos. Admite modelos locales.
- **Captura con desplazamiento** — Une páginas largas automáticamente y revisa el resultado al instante.
- **[Grabación de pantalla](https://github.com/GxDongV/SnipLite-ScreenRecorder)** — Instala el complemento de grabación y guarda una zona en MP4 o GIF.
- **Anotaciones y fijación** — Añade flechas, texto o mosaico. Ajusta el zoom y la opacidad de la imagen fijada.
- **OCR local** — Selecciona y copia texto en chino o inglés y lee códigos QR.

## Vista previa

| Anotación | Grabación | Desplazamiento |
| :---: | :---: | :---: |
| [![Anotación](images/sniplite-annotation-es.png)](images/sniplite-annotation-es.png) | [![Grabación](images/sniplite-recording.png)](images/sniplite-recording.png) | [![Desplazamiento](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

## Atajos

| `F1`　Capturar | `F3`　Fijar |
| :--- | :--- |
| `Ctrl+C`　Copiar imagen | `Ctrl+S`　Guardar como |
| `Ctrl+Alt+O`　Reconocer texto | `Ctrl+Alt+Q`　Leer QR |

Elige entre ocho idiomas en Preferencias → General. Instala el grabador desde el catálogo de complementos.

### Capturar y fijar

Pulsa `F1` y haz clic en una ventana resaltada o arrastra para seleccionar una zona. Añade anotaciones y pulsa `F3` o `Ctrl+T` para fijar la captura sobre las demás ventanas.

### Definir el tamaño exacto

Haz clic en la etiqueta de ancho × alto junto a la selección. Para una captura de 16:9, introduce `1280` y `720` píxeles y confirma. También puedes ajustar una selección existente.

### Ajustar imágenes fijadas

Copia una imagen o texto y pulsa `F3`. Primero se restauran las imágenes ocultas. Usa la rueda para cambiar el zoom y mantenla en movimiento con `Ctrl` pulsado para ajustar la opacidad. Pulsa `Ctrl+0` para recuperar el tamaño original.

## Debate y comentarios

Comparte consejos e ideas en el [grupo de SnipLite en QQ (1136072662)](https://qm.qq.com/q/BTsJrR0pl).

Comunica errores o sugiere funciones en [GitHub Issues](https://github.com/GxDongV/SnipLite/issues). Indica las versiones de SnipLite y Windows, la escala de pantalla, los pasos para reproducir el problema y los registros pertinentes. Puedes recortar la captura al área afectada.

## Licencia y agradecimientos

Desde la v0.4.0, el código de la aplicación y del complemento incluido de captura con desplazamiento se publica bajo [MPL-2.0](../LICENSE). El SDK, los ejemplos y el código publicado hasta la v0.3.40 inclusive conservan la licencia [MIT](../LICENSE-MIT). Consulta el [alcance de las licencias](../NOTICE) y las [directrices de marca](../TRADEMARK.md).

SnipLite usa [ZXing.Net](https://github.com/micjahn/ZXing.Net) para leer códigos QR y de barras, y [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) con PP-OCRv6 Small para el OCR mejorado. Consulta [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) para ver los avisos de las dependencias.
