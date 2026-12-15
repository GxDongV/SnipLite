<p align="center">
  <img src="../logo/SnipLite.png" width="80" height="80" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Windows 用のオープンソースのスクリーンショットツール。F1 で撮影、F3 で最前面に固定。</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><img src="https://img.shields.io/github/v/release/GxDongV/SnipLite?color=1764dd" alt="SnipLite release"></a>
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
  <img src="images/demos/annotate-pin.gif" width="100%" alt="手順に番号を付け、Ctrl+T でピン留め画像に反映">
  <br>
  <em>手順に番号を付け、Ctrl+T でピン留め画像に反映</em>
</p>

## クイックスタート

1. [**Windows x64 版をダウンロード**](https://github.com/GxDongV/SnipLite/releases/latest) · 直接実行するには <code>single.exe</code>、インストールするには <code>setup.exe</code> を選びます。<code>portable.zip</code> はすべて展開して <code>SnipLite.exe</code> を実行します。
2. <kbd>F1</kbd> を押してウィンドウにカーソルを合わせ、ホイールで範囲を調整してクリックします。ドラッグでも選択できます。
3. <kbd>F3</kbd> でピン留めし、左上のペンをクリックして編集します。

スクロール撮影は内蔵です。[録画](https://github.com/GxDongV/SnipLite-ScreenRecorder)は設定のプラグイン一覧からインストールできます。

## 操作デモ

<table>
  <tr>
    <td width="50%" valign="top"><strong>AI 翻訳</strong> <kbd>Ctrl+Alt+T</kbd><br><br><a href="images/demos/translate.gif"><img src="images/demos/translate.gif" width="100%" alt="AI 翻訳"></a><br>画像上で訳文を読むか、段落ごとに原文と比較できます。</td>
    <td width="50%" valign="top"><strong>上下スクロール撮影</strong> <kbd>F1</kbd> → スクロール撮影<br><br><a href="images/demos/scroll.gif"><img src="images/demos/scroll.gif" width="100%" alt="上下スクロール撮影"></a><br>ページの途中から上下にスクロールして撮影できます。</td>
  </tr>
  <tr>
    <td width="50%" valign="top"><strong>文字認識（OCR）</strong> <kbd>Ctrl+Alt+O</kbd><br><br><a href="images/demos/ocr.gif"><img src="images/demos/ocr.gif" width="100%" alt="文字認識（OCR）"></a><br>範囲を指定し、コピーしたい文字だけをドラッグで選択します。</td>
    <td width="50%" valign="top"><strong>録画時のマウス効果</strong> <kbd>F1</kbd> → 録画<br><br><a href="images/demos/record.gif"><img src="images/demos/record.gif" width="100%" alt="録画時のマウス効果"></a><br>6 種類の軌跡をプレビューでき、クリック時の GIF も指定できます。</td>
  </tr>
</table>

<details>
<summary>注釈、録画、スクロール撮影の静止画を見る</summary>

| 注釈 | 画面録画 | スクロール撮影 |
| :---: | :---: | :---: |
| [![注釈](images/sniplite-annotation-ja.png)](images/sniplite-annotation-ja.png) | [![画面録画](images/sniplite-recording.png)](images/sniplite-recording.png) | [![スクロール撮影](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

</details>

## ショートカット

| `F1`　撮影 | `F3`　最前面に固定 |
| :--- | :--- |
| `Ctrl+C`　画像をコピー | `Ctrl+S`　名前を付けて保存 |
| `Ctrl+Alt+O`　文字認識 | `Ctrl+Alt+Q`　QR 読み取り |

設定 → 一般 → 表示言語で 8 言語から選べます。

### ピクセル単位でサイズを指定

選択枠の横にある「幅 × 高さ」をクリックします。16:9 なら幅に `1280`、高さに `720` を入力して確定します。選択後も変更できます。

### 固定画像の操作

画像や文字をコピーして `F3` を押します。非表示の画像がある場合は先に再表示されます。ホイールで拡大縮小、`Ctrl` を押しながら回すと透明度を調整できます。`Ctrl+0` で元のサイズに戻ります。

## 交流とフィードバック

[SnipLite の QQ グループ（1136072662）](https://qm.qq.com/q/BTsJrR0pl) で使い方のコツやアイデアを共有できます。

不具合の報告や機能の提案は [GitHub Issues](https://github.com/GxDongV/SnipLite/issues) へ。SnipLite と Windows のバージョン、表示倍率、再現手順、関連ログを添えてください。画像は該当部分だけで十分です。

## ライセンスと謝辞

v0.4.0 から、本体と同梱のスクロール撮影プラグインのソースコードには [MPL-2.0](../LICENSE) が適用されます。プラグイン SDK、サンプル、v0.3.40 以前のコードは引き続き [MIT](../LICENSE-MIT) です。[適用範囲](../NOTICE)と[ブランドガイドライン](../TRADEMARK.md)をご覧ください。

QR コードとバーコードの読み取りには [ZXing.Net](https://github.com/micjahn/ZXing.Net)、ローカル OCR には [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) と PP-OCRv6 Tiny を使用しています。Small は必要に応じてダウンロードできます。依存関係の表記は [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) をご覧ください。

## スター数の推移

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="100%" alt="スター数の推移">
    </picture>
  </a>
</p>
