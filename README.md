<p align="center">
  <img src="logo/SnipLite.png" width="80" height="80" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Windows 开源截图工具，按 F1 截图，按 F3 贴到桌面。</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><img src="https://img.shields.io/github/v/release/GxDongV/SnipLite?color=1764dd" alt="SnipLite release"></a>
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
  <img src="docs/images/demos/annotate-pin.gif" width="100%" alt="给贴图加上步骤编号，按 Ctrl+T 更新原贴图">
  <br>
  <em>给贴图加上步骤编号，按 Ctrl+T 更新原贴图</em>
</p>

## 快速开始

1. [**下载 Windows x64 版**](https://github.com/GxDongV/SnipLite/releases/latest) · 推荐基础精简版 <code>setup.exe</code>。带 <code>enhanced</code> 的安装包预装增强 OCR，带 <code>offline</code> 的完整版可离线安装 .NET。
2. 按 <kbd>F1</kbd>，指向窗口或控件，滚动滚轮调整范围，单击确认。也可以直接拖出选区。
3. 按 <kbd>F3</kbd> 将选区贴到桌面。点击贴图左上角的画笔可继续编辑。

四种安装包均会自动选择适合当前 Windows 环境的启动方式。安装后请使用快捷方式或安装目录下的 <code>SnipLite.exe</code>。

长截图已内置。需要录屏时，打开「首选项 → 插件 → 发现插件」，安装并启用[屏幕录制插件](https://github.com/GxDongV/SnipLite-ScreenRecorder)。

## 功能演示

<table>
  <tr>
    <td width="50%" valign="top"><strong>AI 截图翻译</strong> <kbd>Ctrl+Alt+T</kbd><br><br><a href="docs/images/demos/translate.gif"><img src="docs/images/demos/translate.gif" width="100%" alt="AI 截图翻译"></a><br>原位查看译文，或切到对照面板逐段核对。</td>
    <td width="50%" valign="top"><strong>双向长截图</strong> <kbd>F1</kbd> → 长截图<br><br><a href="docs/images/demos/scroll.gif"><img src="docs/images/demos/scroll.gif" width="100%" alt="双向长截图"></a><br>从页面中间开始，先向上补齐，再向下接着截。</td>
  </tr>
  <tr>
    <td width="50%" valign="top"><strong>OCR 选字复制</strong> <kbd>Ctrl+Alt+O</kbd><br><br><a href="docs/images/demos/ocr.gif"><img src="docs/images/demos/ocr.gif" width="100%" alt="OCR 选字复制"></a><br>框选一段文字，拖动选中要复制的部分。</td>
    <td width="50%" valign="top"><strong>录屏鼠标动效</strong> <kbd>F1</kbd> → 录制<br><br><a href="docs/images/demos/record.gif"><img src="docs/images/demos/record.gif" width="100%" alt="录屏鼠标动效"></a><br>预览六种拖尾样式，点击动画也能换成自己的 GIF。</td>
  </tr>
</table>

<details>
<summary>查看标注、录屏和长截图的静态截图</summary>

| 截图标注 | 屏幕录制 | 长截图 |
| :---: | :---: | :---: |
| [![截图标注](docs/images/sniplite-annotation-zh-CN.png)](docs/images/sniplite-annotation-zh-CN.png) | [![屏幕录制](docs/images/sniplite-recording.png)](docs/images/sniplite-recording.png) | [![长截图](docs/images/sniplite-scroll.png)](docs/images/sniplite-scroll.png) |

</details>

## 常用操作

| `F1`　截图 | `F3`　置顶贴图 |
| :--- | :--- |
| `Ctrl+C`　复制截图 | `Ctrl+S`　另存为 |
| `Ctrl+Alt+O`　识别文字 | `Ctrl+Alt+Q`　识别二维码 |

在「首选项 → 常规 → 显示语言」中可切换八种界面语言。

快捷键冲突时，点击通知中的「前往设置」，或打开「首选项 → 控制 → 全局快捷键」。被占用的组合键旁会显示感叹号和提示。点击该行的「更改」可换键，或关闭占用它的程序后点击「重新检测」。其他可用的快捷键和托盘菜单仍可使用。

在「首选项 → 界面 → 快捷键提示」可以统一隐藏按键提示，也可以只隐藏截屏提示条或放大镜中的按键说明。重新开启总开关后会恢复之前的分项选择。快捷键和操作通知仍可单独设置。

在「首选项 → 界面 → 操作通知」管理屏幕右下角的弹窗。可以关闭全部通知，也可以只关复制或保存成功通知，保留操作失败和快捷键冲突提醒。关闭总开关会记住每项选择。关闭冲突通知后，仍可在「控制 → 全局快捷键」查看被占用的组合键。

### 在电脑之间迁移设置

在原电脑的「首选项 → 常规 → 配置与日志」点击「导出配置」，将生成的 JSON 文件复制到新电脑。在新电脑同一位置点击「导入配置」，选择该文件并确认。也可以直接选择旧版完整的 `settings.json`。设置立即生效，无需重启。「更改位置」用于移动当前配置的保存位置。

导入前，已有的有效配置会备份在原文件旁，文件名后加 `.before-import.bak`。本机开机启动设置保持不变，源电脑的保存目录不可用时沿用本机目录。截图历史、插件安装包和翻译密钥不随配置迁移。分享文件前请检查其中的个人路径。

### 标注、复制与保存

按 `F1` 选好区域，用箭头指明位置，按 `N` 连续标注步骤，按 `T` 加文字。需要遮住信息时，选用马赛克。按 `Ctrl+C` 复制，按 `Ctrl+S` 另存为，也可以按 `Ctrl+T` 贴到桌面。

点击保存、按 `Ctrl+S` 另存为或按 `Ctrl+Shift+S` 快速保存，成功后默认关闭截图窗口。需要继续标注时，可在「首选项 → 截屏 → 行为」关闭「保存后自动关闭截图窗口」。取消保存或保存失败会保留选区和标注。右键松开时退出截图，桌面和下方应用不会弹出右键菜单。

### 输入精确的截图尺寸

按 `F1` 后，单击选框旁的「宽 × 高」标签，分别输入宽度和高度（像素）。例如要截一张 16∶9 的图片，输入 `1280` 和 `720`，确认后即可继续标注或保存。也可以直接选择宽高比，确认后拖动手柄即可等比例调整选区。

### 用马克笔划词

在 F1 截图选区或图片查看器中，点击马克笔或按 `H`，默认进入「划词」。本地识别完成后，拖动选择要高亮的文字，松开鼠标即可标注。可以换色、调整不透明度或继续划选。跨行划选按一笔撤销。未识别到的文字可以用「涂抹」或「框选」标注。再次打开马克笔时会回到「划词」。

### 使用贴图

- **贴出剪贴板内容**　复制图片或文字后按 `F3`。资源管理器中「复制文件地址」得到的路径会按原文贴出。如果有隐藏的贴图，第一次按 `F3` 会先恢复它们。
- **复制全部文字**　右键贴图，在「复制图像」下方选择「复制全部文字」，或默认按住 `Shift` 单击右键。文字贴图直接复制原文，图片和编辑后的贴图通过 OCR 识别整张图。没有识别到文字时保留剪贴板原内容。
- **调整贴图**　拖动任意一条边或一个角可以等比缩放。拖动图片内部可移动贴图，按住空格拖动可避开文字选取。滚轮缩放，`Ctrl` + 滚轮调整透明度，`Ctrl+0` 恢复原始大小。
- **编辑贴图**　点击左上角画笔或右键选择「标注贴图」，直接在贴图上标注或裁剪。编辑时仍可操作桌面和其他窗口。未选工具时拖动贴图，工具栏会跟随移动。拖动工具栏左侧的手柄可单独调整位置。
- **完成编辑**　点击「复制」右侧的 ✓ 或按 `Enter`、`Ctrl+T`，在当前位置更新原贴图。右键选「另贴一张」可保留原图。点击取消可放弃本次修改。

### 在贴图和图片查看器中使用插件

打开「首选项 → 界面 → 工具栏 → 在其他功能中使用」，按需开启已启用的图片处理或导出插件。每个开关同时控制贴图编辑和图片查看器，默认关闭，和 F1 工具栏的显示设置相互独立。点击插件按钮会把当前图片及标注交给插件，处理结果在新窗口预览，原图保留。长截图等需要采集屏幕的功能只在 F1 工具栏提供按钮。

### 找回之前的截图

右键托盘图标，选择「截屏历史」。按日期筛选后，可以重新复制、贴图、编辑或另存为。默认保留最近 20 张截图。

### 配置 AI 翻译

在「首选项 → 常规 → 翻译服务」中选择 DeepSeek、OpenAI 等服务，或连接本机的 Ollama、LM Studio。按 `Ctrl+Alt+T` 框选文字。原位翻译时按住「原位」查看原文，松开恢复译文。

OCR 在本机运行。基础版内置 Tiny，增强版另含 Small。小字、混排或日文识别不准时，可在**首选项 → 常规 → 识别引擎**切换到 Small。未安装时可直接下载（约 25 MiB），也可导入 [Small 1.0.0 离线 ZIP](https://github.com/GxDongV/SnipLite/releases/download/ocr-models-v1/SnipLite-OCR-Small-1.0.0.zip)。

使用云端 AI 翻译时，SnipLite 会向所选服务发送识别出的文字、语言和段落编号，不上传截图原图。

## 讨论与反馈

欢迎加入 [GxDongV/SnipLite 交流群（QQ 群号 1136072662）](https://qm.qq.com/q/BTsJrR0pl)，交流使用技巧和功能建议。

欢迎通过 [GitHub Issues](https://github.com/GxDongV/SnipLite/issues) 反馈问题或提出功能建议。反馈时请提供程序版本、Windows 版本、屏幕缩放比例、复现步骤和相关日志。截图可仅保留与问题有关的区域。

安装失败时，可在安装向导中点击「定位安装日志」，或在 `%TEMP%` 中按安装时间查找 `Setup Log *.txt`，确认文件内包含 SnipLite。v0.4.5 和更早版本需在运行安装包时加上 `/LOG` 才能生成日志。请关闭安装器后再收集完整日志，公开反馈前隐去用户名、私人路径和敏感命令行参数。

## 许可证与致谢

从 v0.4.0 起，主程序和内置长截图插件的源码采用 [MPL-2.0](LICENSE)。插件 SDK、示例及 v0.3.40 和更早版本的项目代码继续采用 [MIT](LICENSE-MIT)。详见[许可范围](NOTICE)和[品牌使用说明](TRADEMARK.md)。

二维码与条码解码使用 [ZXing.Net](https://github.com/micjahn/ZXing.Net)，相关依赖声明见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。OCR 使用 [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) 与 PP-OCRv6 Tiny / Small。

## Star 增长曲线

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="100%" alt="Star 增长曲线">
    </picture>
  </a>
</p>
