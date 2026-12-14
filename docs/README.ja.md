<p align="center">
  <img src="../logo/SnipLite.png" width="64" height="64" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Windows 用のオープンソースのスクリーンショットツール。F1 で撮影、F3 で最前面に固定。</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/stargazers"><img src="https://img.shields.io/github/stars/GxDongV/SnipLite?style=flat&amp;color=E59B18" alt="GitHub stars"></a>
  <a href="https://github.com/GxDongV/SnipLite/forks"><img src="https://img.shields.io/github/forks/GxDongV/SnipLite?style=flat&amp;color=596CCB" alt="GitHub forks"></a>
  <a href="https://github.com/GxDongV/SnipLite/releases"><img src="https://img.shields.io/github/downloads/GxDongV/SnipLite/total?color=009B76" alt="GitHub release asset downloads"></a>
</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>Windows x64 版をダウンロード</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://qm.qq.com/q/BTsJrR0pl">QQ グループ 1136072662</a> · <a href="https://github.com/GxDongV/SnipLite/issues">問題を報告</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · [English](README.en.md) · [繁體中文](README.zh-TW.md) · **日本語** · [한국어](README.ko.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Español](README.es.md)
<!-- languages:end -->

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="360" alt="スター数の推移">
    </picture>
  </a>
</p>

## 主な機能

- **自動選択**　ウィンドウや操作部品を検出し、ホイールで範囲を調整できます。
- **AI 翻訳** (`Ctrl+Alt+T`)　ページ全体の文脈で翻訳し、画像上または段落ごとの対訳で表示。ローカルモデルにも対応。
- **スクロール撮影**　ページを自動でスクロールし、結合結果をその場で確認できます。
- **[画面録画](https://github.com/GxDongV/SnipLite-ScreenRecorder)**　録画プラグインで選択範囲を MP4 または GIF に保存できます。
- **注釈と固定**　矢印、文字、モザイクを追加し、固定した画像の倍率や透明度を調整できます。
- **ローカル OCR**　画像から中国語や英語を選択してコピー。QR コードも読み取れます。

## プレビュー

| 注釈 | 画面録画 | スクロール撮影 |
| :---: | :---: | :---: |
| [![注釈](images/sniplite-annotation-ja.png)](images/sniplite-annotation-ja.png) | [![画面録画](images/sniplite-recording.png)](images/sniplite-recording.png) | [![スクロール撮影](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

## ショートカット

| `F1`　撮影 | `F3`　最前面に固定 |
| :--- | :--- |
| `Ctrl+C`　画像をコピー | `Ctrl+S`　名前を付けて保存 |
| `Ctrl+Alt+O`　文字認識 | `Ctrl+Alt+Q`　QR 読み取り |

設定 → 一般 → 表示言語で 8 言語から選べます。録画機能はプラグインの検索画面から追加できます。

### 撮影して最前面に固定

`F1` を押し、強調されたウィンドウをクリックするかドラッグで範囲を選びます。注釈を加えたら `F3` または `Ctrl+T` で固定します。

### ピクセル単位でサイズを指定

選択枠の横にある「幅 × 高さ」をクリックします。16:9 なら幅に `1280`、高さに `720` を入力して確定します。選択後も変更できます。

### 固定画像の操作

画像や文字をコピーして `F3` を押します。非表示の画像がある場合は先に再表示されます。ホイールで拡大縮小、`Ctrl` を押しながら回すと透明度を調整できます。`Ctrl+0` で元のサイズに戻ります。

## 交流とフィードバック

[SnipLite の QQ グループ（1136072662）](https://qm.qq.com/q/BTsJrR0pl) で使い方のコツやアイデアを共有できます。

不具合の報告や機能の提案は [GitHub Issues](https://github.com/GxDongV/SnipLite/issues) へ。SnipLite と Windows のバージョン、表示倍率、再現手順、関連ログを添えてください。画像は該当部分だけで十分です。

## ライセンスと謝辞

v0.4.0 から、本体と同梱のスクロール撮影プラグインのソースコードには [MPL-2.0](../LICENSE) が適用されます。プラグイン SDK、サンプル、v0.3.40 以前のコードは引き続き [MIT](../LICENSE-MIT) です。[適用範囲](../NOTICE)と[ブランドガイドライン](../TRADEMARK.md)をご覧ください。

QR コードとバーコードの読み取りには [ZXing.Net](https://github.com/micjahn/ZXing.Net)、拡張 OCR には [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) と PP-OCRv6 Small を使用しています。依存関係の表記は [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) をご覧ください。
