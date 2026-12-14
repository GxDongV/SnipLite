<p align="center">
  <img src="../logo/SnipLite.png" width="64" height="64" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Windows 開源截圖工具，按 F1 截圖，按 F3 釘在桌面上。</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/stargazers"><img src="https://img.shields.io/github/stars/GxDongV/SnipLite?style=flat&amp;color=E59B18" alt="GitHub stars"></a>
  <a href="https://github.com/GxDongV/SnipLite/forks"><img src="https://img.shields.io/github/forks/GxDongV/SnipLite?style=flat&amp;color=596CCB" alt="GitHub forks"></a>
  <a href="https://github.com/GxDongV/SnipLite/releases"><img src="https://img.shields.io/github/downloads/GxDongV/SnipLite/total?color=009B76" alt="GitHub release asset downloads"></a>
</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>下載 Windows x64 版</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://qm.qq.com/q/BTsJrR0pl">QQ 交流群組 1136072662</a> · <a href="https://github.com/GxDongV/SnipLite/issues">問題回報</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · [English](README.en.md) · **繁體中文** · [日本語](README.ja.md) · [한국어](README.ko.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Español](README.es.md)
<!-- languages:end -->

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="360" alt="Star 成長曲線">
    </picture>
  </a>
</p>

## 主要功能

- **智慧選取**　自動辨識視窗與控制項，滾動滑鼠滾輪調整選取範圍。
- **AI 翻譯** (`Ctrl+Alt+T`)　依整頁上下文翻譯，可原位閱讀或逐段對照，也支援本機模型。
- **長截圖**　自動捲動並拼接網頁和文件，即時預覽結果。
- **[螢幕錄製](https://github.com/GxDongV/SnipLite-ScreenRecorder)**　安裝錄影外掛後，框選範圍即可錄製 MP4 或 GIF。
- **標註與貼圖**　加上箭頭、文字或馬賽克，置頂後可縮放、調整透明度。
- **本機 OCR**　在截圖中選取並複製中英文，也能辨識 QR 碼。

## 介面預覽

| 截圖標註 | 螢幕錄製 | 長截圖 |
| :---: | :---: | :---: |
| [![截圖標註](images/sniplite-annotation-zh-TW.png)](images/sniplite-annotation-zh-TW.png) | [![螢幕錄製](images/sniplite-recording.png)](images/sniplite-recording.png) | [![長截圖](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

## 常用操作

| `F1`　截圖 | `F3`　置頂貼圖 |
| :--- | :--- |
| `Ctrl+C`　複製截圖 | `Ctrl+S`　另存新檔 |
| `Ctrl+Alt+O`　辨識文字 | `Ctrl+Alt+Q`　掃描 QR 碼 |

在「首選項 → 常規 → 顯示語言」切換 8 種介面語言。在「外掛 → 探索外掛」安裝錄影外掛。

### 截圖後直接貼到桌面

按 `F1`，點選反白的視窗或拖曳選取範圍。加上標註後按 `F3` 或 `Ctrl+T` 即可置頂。

### 輸入精確的截圖尺寸

點選選框旁的「寬 × 高」標籤，分別輸入像素寬度與高度。例如輸入 `1280` 和 `720`，確認後就能擷取 16:9 的畫面。已選取的範圍也能用此標籤調整。

### 使用貼圖

複製圖片或文字後按 `F3` 即可貼出。若有隱藏的貼圖，會先恢復顯示。滾輪可縮放，按住 `Ctrl` 滾動可調整透明度，`Ctrl+0` 恢復原始大小。

## 討論與回饋

歡迎加入 [GxDongV/SnipLite 交流群組（QQ 群號 1136072662）](https://qm.qq.com/q/BTsJrR0pl)，分享使用技巧與功能建議。

歡迎透過 [GitHub Issues](https://github.com/GxDongV/SnipLite/issues) 回報問題或提出建議。請提供程式版本、Windows 版本、螢幕縮放比例、重現步驟與相關記錄。截圖可只保留相關區域。

## 授權與致謝

自 v0.4.0 起，主程式和內建長截圖外掛的原始碼採用 [MPL-2.0](../LICENSE)。外掛 SDK、範例及 v0.3.40 與更早版本的專案程式碼仍採用 [MIT](../LICENSE-MIT)。詳見[授權範圍](../NOTICE)與[品牌使用說明](../TRADEMARK.md)。

QR 碼與條碼解碼使用 [ZXing.Net](https://github.com/micjahn/ZXing.Net)，相關聲明見 [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)。增強 OCR 使用 [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) 與 PP-OCRv6 Small。
