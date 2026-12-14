# SnipLite logo

`SnipLite.svg` 是 v0.4.0 起使用的透明背景矢量源文件。三个蓝色取景框角（`#1764DD`）代表截图，右上角的绿色图钉（`#009B76`）代表置顶贴图。旧版图标使用四角框和绿色斜线。

- `SnipLite.png`：512 × 512 透明背景预览。
- `SnipLite.ico`：16、20、24、32、40、48、64、128、256 像素的 Windows 图标，用于程序文件、默认托盘、窗口和安装程序。

修改 SVG 后，在 Windows 仓库根目录运行 `powershell -STA -File scripts/generate-logo.ps1` 重新生成 PNG 和 ICO，再构建程序。脚本使用 WPF 渲染当前 SVG 的方形画布、圆头描边、填充路径和矩阵变换。
