<p align="center">
  <img src="../logo/SnipLite.png" width="64" height="64" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Outil de capture libre pour Windows. F1 pour capturer, F3 pour épingler.</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/stargazers"><img src="https://img.shields.io/github/stars/GxDongV/SnipLite?style=flat&amp;color=E59B18" alt="GitHub stars"></a>
  <a href="https://github.com/GxDongV/SnipLite/forks"><img src="https://img.shields.io/github/forks/GxDongV/SnipLite?style=flat&amp;color=596CCB" alt="GitHub forks"></a>
  <a href="https://github.com/GxDongV/SnipLite/releases"><img src="https://img.shields.io/github/downloads/GxDongV/SnipLite/total?color=009B76" alt="GitHub release asset downloads"></a>
</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>Télécharger pour Windows x64</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://qm.qq.com/q/BTsJrR0pl">Groupe QQ 1136072662</a> · <a href="https://github.com/GxDongV/SnipLite/issues">Signaler un problème</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · [English](README.en.md) · [繁體中文](README.zh-TW.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · **Français** · [Deutsch](README.de.md) · [Español](README.es.md)
<!-- languages:end -->

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="360" alt="Évolution des étoiles">
    </picture>
  </a>
</p>

## Fonctions

- **Sélection intelligente** — Détectez les fenêtres et les contrôles, puis ajustez la zone à la molette.
- **Traduction IA** (`Ctrl+Alt+T`) — Traduisez la page en contexte, sur l’image ou en regard du texte original. Modèles locaux acceptés.
- **Capture avec défilement** — Assemblez automatiquement les pages et suivez le résultat en direct.
- **[Enregistrement](https://github.com/GxDongV/SnipLite-ScreenRecorder)** — Le module de capture vidéo enregistre une zone en MP4 ou GIF.
- **Annotation et épinglage** — Ajoutez flèches, texte et mosaïque. Réglez le zoom et l’opacité de l’image épinglée.
- **OCR local** — Copiez du texte chinois ou anglais depuis la capture et lisez les codes QR.

## Aperçu

| Annotation | Enregistrement | Défilement |
| :---: | :---: | :---: |
| [![Annotation](images/sniplite-annotation-fr.png)](images/sniplite-annotation-fr.png) | [![Enregistrement](images/sniplite-recording.png)](images/sniplite-recording.png) | [![Défilement](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

## Raccourcis

| `F1`　Capturer | `F3`　Épingler |
| :--- | :--- |
| `Ctrl+C`　Copier l’image | `Ctrl+S`　Enregistrer sous |
| `Ctrl+Alt+O`　Reconnaître le texte | `Ctrl+Alt+Q`　Lire un code QR |

Choisissez parmi huit langues dans Préférences → Général. Installez l’enregistreur depuis le catalogue des modules.

### Capturer et épingler

Appuyez sur `F1`, puis cliquez sur une fenêtre en surbrillance ou tracez une sélection. Annotez la capture et épinglez-la au premier plan avec `F3` ou `Ctrl+T`.

### Régler la taille au pixel près

Cliquez sur « largeur × hauteur » près de la sélection. Pour une capture 16:9, saisissez `1280` et `720` pixels, puis validez. Vous pouvez ajuster une sélection existante de la même façon.

### Ajuster les images épinglées

Copiez une image ou du texte et appuyez sur `F3`. Les images masquées réapparaissent en premier. La molette règle le zoom, et `Ctrl` avec la molette règle l’opacité. `Ctrl+0` rétablit la taille initiale.

## Discussion et retours

Échangez des astuces et des idées dans le [groupe QQ de SnipLite (1136072662)](https://qm.qq.com/q/BTsJrR0pl).

Signalez un problème ou suggérez une fonctionnalité sur [GitHub Issues](https://github.com/GxDongV/SnipLite/issues). Précisez les versions de SnipLite et de Windows, l’échelle d’affichage, les étapes de reproduction et les journaux utiles. Une capture limitée à la zone concernée suffit.

## Licence et remerciements

À partir de la v0.4.0, le code source de l’application et du module de capture avec défilement est sous [MPL-2.0](../LICENSE). Le SDK, les exemples et le code publié jusqu’à la v0.3.40 incluse restent sous [MIT](../LICENSE-MIT). Voir le [périmètre des licences](../NOTICE) et les [règles de marque](../TRADEMARK.md).

SnipLite utilise [ZXing.Net](https://github.com/micjahn/ZXing.Net) pour les codes QR et les codes-barres, ainsi que [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) et PP-OCRv6 Small pour l’OCR amélioré. Voir [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) pour les dépendances.
