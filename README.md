<p align="center">
  <img src="logo/SnipLite.png" width="64" height="64" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Windows 开源截图工具，按 F1 截图，按 F3 贴到桌面。</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/stargazers"><img src="https://img.shields.io/github/stars/GxDongV/SnipLite?style=flat&amp;color=E59B18" alt="GitHub 星标数"></a>
  <a href="https://github.com/GxDongV/SnipLite/forks"><img src="https://img.shields.io/github/forks/GxDongV/SnipLite?style=flat&amp;color=596CCB" alt="GitHub forks"></a>
  <a href="https://github.com/GxDongV/SnipLite/releases"><img src="https://img.shields.io/github/downloads/GxDongV/SnipLite/total?color=009B76" alt="所有版本的附件累计下载次数"></a>
</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>下载 Windows x64 版</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://qm.qq.com/q/BTsJrR0pl">QQ 交流群 1136072662</a> · <a href="https://github.com/GxDongV/SnipLite/issues">问题反馈</a>
</p>

<!-- languages:start -->
**简体中文** · [English](docs/README.en.md) · [繁體中文](docs/README.zh-TW.md) · [日本語](docs/README.ja.md) · [한국어](docs/README.ko.md) · [Français](docs/README.fr.md) · [Deutsch](docs/README.de.md) · [Español](docs/README.es.md)
<!-- languages:end -->

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="360" alt="Star 增长曲线">
    </picture>
  </a>
</p>

## 核心功能

- **智能选区**　自动识别窗口和控件，滚轮切换选区范围。
- **AI 翻译** (`Ctrl+Alt+T`)　结合全文翻译，原位看译文或逐段对照，支持本地模型。
- **长截图**　自动滚动拼接网页和文档，也可手动从中间向上、向下截取，在缩略图上调整保留范围。
- **[屏幕录制](https://github.com/GxDongV/SnipLite-ScreenRecorder)**　在「首选项 → 插件 → 发现插件」安装录屏插件，框选录制 MP4 或 GIF。
- **标注与贴图**　用箭头、文字和马赛克标记截图，置顶后可缩放、调透明度。
- **本地 OCR 与扫码**　在本机识别中英文，拖选即可复制，也能读取二维码。

## 界面预览

| 截图标注 | 屏幕录制 | 长截图 |
| :---: | :---: | :---: |
| [![截图标注](docs/images/sniplite-annotation-zh-CN.png)](docs/images/sniplite-annotation-zh-CN.png) | [![屏幕录制](docs/images/sniplite-recording.png)](docs/images/sniplite-recording.png) | [![长截图](docs/images/sniplite-scroll.png)](docs/images/sniplite-scroll.png) |

## 常用操作

| `F1`　截图 | `F3`　置顶贴图 |
| :--- | :--- |
| `Ctrl+C`　复制截图 | `Ctrl+S`　另存为 |
| `Ctrl+Alt+O`　识别文字 | `Ctrl+Alt+Q`　识别二维码 |

在「首选项 → 常规 → 显示语言」切换界面语言，支持简繁中文、英语、日语、韩语、法语、德语和西班牙语。

### 截图后直接贴到桌面

按 `F1`，单击高亮的窗口或控件，也可以拖出自定义选区。需要标注时，先画箭头或加文字，再按 `F3` 或 `Ctrl+T` 把选区置顶。按 `Ctrl+C` 复制截图，按 `Ctrl+S` 另存为文件。

### 输入精确的截图尺寸

按 `F1` 后，单击选框旁的「宽 × 高」标签，分别输入宽度和高度（像素）。例如要截一张 16∶9 的图片，输入 `1280` 和 `720`，确认后即可继续标注或保存。也可以直接选择宽高比，确认后拖动手柄即可等比例调整选区。

### 使用贴图

- **贴出剪贴板内容**　复制图片或文字后按 `F3`。如果有隐藏的贴图，第一次按 `F3` 会先恢复它们。
- **调整贴图**　拖动贴图可以移动位置，滚轮缩放，`Ctrl` + 滚轮调整透明度，`Ctrl+0` 恢复原始大小。

## 讨论与反馈

欢迎加入 [GxDongV/SnipLite 交流群（QQ 群号 1136072662）](https://qm.qq.com/q/BTsJrR0pl)，交流使用技巧和功能建议。

欢迎通过 [GitHub Issues](https://github.com/GxDongV/SnipLite/issues) 反馈问题或提出功能建议。反馈时请提供程序版本、Windows 版本、屏幕缩放比例、复现步骤和相关日志。截图可仅保留与问题有关的区域。

## 许可证与致谢

从 v0.4.0 起，主程序和内置长截图插件的源码采用 [MPL-2.0](LICENSE)。插件 SDK、示例及 v0.3.40 和更早版本的项目代码继续采用 [MIT](LICENSE-MIT)。详见[许可范围](NOTICE)和[品牌使用说明](TRADEMARK.md)。

二维码与条码解码使用 [ZXing.Net](https://github.com/micjahn/ZXing.Net)，相关依赖声明见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。增强 OCR 使用 [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) 与 PP-OCRv6 Small。
