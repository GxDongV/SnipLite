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
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>下載 Windows x64 版</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://github.com/GxDongV/SnipLite/issues">問題回報</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · [English](README.en.md) · **繁體中文** · [日本語](README.ja.md) · [한국어](README.ko.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Español](README.es.md)
<!-- languages:end -->

按 **F1** 框選畫面，再按 **F3** 將截圖釘在視窗上方。選取範圍內可直接標註、擷取文字、翻譯和辨識 QR 碼。

**AI 截圖翻譯 · v0.4.0 預覽**　按 **Ctrl + Alt + T** 框選，將辨識出的全文與段落編號一次送給模型。切換「原位」與「對照」會沿用同一份譯文。將滑鼠移到段落上，即可在原圖定位。可選 DeepSeek、OpenAI，或使用 Ollama、LM Studio 的本機模型。

## 界面預覽

### 擷取與塗鴉標註

使用目前程式的工具列與繪圖工具展示標註效果：矩形、橢圓、箭頭、畫筆、螢光筆、可編輯文字與像素馬賽克。

![SnipLite 繁體中文擷取與塗鴉標註介面](images/sniplite-annotation-zh-TW.png)

### 首選項

目前程式的繁體中文首選項介面（淺色模式）。

![SnipLite 繁體中文首選項介面](images/sniplite-preferences-zh-TW.png)

## 亮點

- **截圖後直接識別文字**：工具欄內置 OCR，在原圖上拖動選字，支持全選、複製，按 Esc 返回標注。中英文日常辨識在本機完成，無需 API Key；也可在首選項中切換 Windows 系統辨識。
- **二維碼結果就地顯示**：二維碼及常見條碼識別結果顯示在工具欄下方，點擊右側按鈕複製完整內容，長結果支持省略與懸停查看。
- **譯文直接覆蓋原文**：點擊工具欄「譯」，預設英語轉中文，譯文按文字塊覆蓋到截圖原位置；完整工具欄保持可用，下方一行選擇語言、查看翻譯狀態，通過獨立圖標切換原文與譯文。
- **文字標注可以反覆修改**：已有文字可再次點擊編輯，定位插入、拖動選字、替換內容，支持字體、字號、粗體與斜體。工字形光標隨字號調整，文字框可移動和縮放。
- **常用標注工具齊全**：矩形、橢圓、多種箭頭、畫筆、半透明馬克筆、像素馬賽克與橡皮擦，支持調色、大小調整及撤銷、重做。
- **把參考圖貼在桌面上**：圖片置頂顯示，拖動移動、滾輪縮放、調整透明度；支持隱藏與恢復貼圖、貼圖分組、縮略圖和滑鼠穿透，也可將剪貼板文字轉成圖片。
- **精細選區與取色**：窗口及可訪問控件自動框選、全屏輔助十字線、像素放大鏡、RGB / HEX 取色，拖動滑鼠可隨時自定義截圖範圍。
- **八語言介面**：預設跟隨 Windows 顯示語言，可手動切換英語、簡繁中文、日語、韓語、法語、德語和西班牙語，切換後即時生效。
- **本地識別，可選在線翻譯**：OCR、條碼解碼與圖片處理均在本機完成；點擊翻譯時僅將提取的文字發送給所選翻譯服務，不上傳截圖。

## 下載與啟動

在 [Releases](https://github.com/GxDongV/SnipLite/releases) 選擇 Windows x64 版本：

| 版本 | 使用方式 |
| --- | --- |
| `single.exe` 單文件版 | 下載一個 EXE 後直接運行 |
| `setup.exe` 安裝版 | 通過向導安裝，提供開始菜單快捷方式和卸載入口 |
| `portable.zip` 解壓版 | 完整解壓後運行 `SnipLite.exe` |

這三種發布包均包含 .NET 運行時，無需另外安裝 .NET。單文件版首次啟動會釋放原生依賴。專案授權、品牌說明與第三方授權可在「幫助 → 開源許可證」中離線查看。

當前目標系統最低為 Windows 10 2004（Build 19041）。實際可用性還取決於所用 .NET 運行時與系統組件。增強 OCR 模型隨程序附帶，首次使用時加載，無需聯網下載。

## 常用操作

以下為預設綁定，可在「首選項 → 控制」修改全局快捷鍵。

| 操作 | 功能 |
| --- | --- |
| `F1` | 開始截圖 |
| `F3` | 已有截圖選區時直接貼出當前選區；平時貼出剪貼板圖片或恢復貼圖 |
| `Ctrl+Alt+O` | 框選後識別文字並複製 |
| `Ctrl+Alt+Q` | 框選識別二維碼 / 條碼，顯示可複製結果 |
| 單擊高亮區域 / 拖動滑鼠 | 自動選區 / 自定義選區 |
| 滑鼠右鍵 | 取消當前截圖 |
| `Alt` / `C` | 顯示放大鏡 / 複製指針處顏色 |
| `Enter` / `Ctrl+C` | 確認當前截圖 / 複製截圖 |
| `Ctrl+S` / `Ctrl+T` | 另存為 / 將選區貼到桌面 |
| `Ctrl+Z` / `Ctrl+Y` | 撤銷 / 重做標注 |

### 用滾輪框選父元素和子元素

按 `F1` 進入截圖。確認選區前，把滑鼠停在圖示或控制項上，直接捲動滾輪。向上捲一格選取父元素，向下捲一格選取游標下的子元素。按一下反白框即可確認選區。按住 `Alt` 捲動滾輪可調整放大鏡倍率。

請在截圖首選項的行為頁面啟用介面元素偵測，並在按鍵頁面保持滑鼠滾輪功能啟用。

### 標注與識別

選區後通過工具欄使用矩形、橢圓、箭頭、畫筆、馬克筆、文字、馬賽克和橡皮擦。

文字工具下，單擊已有文字即可繼續編輯；按 Enter 提交，Shift+Enter 換行，Esc 取消本輪修改。拖動文字框邊緣移動文字，右下角手柄用於縮放。

點擊 **OCR** 後按鈕保持選中，上方完整工具欄保留，下方另加狀態行顯示識別進度和劃詞提示。拖動選字、Ctrl+A 全選、Ctrl+C 複製；狀態行「複製文字」複製選中文字，未選字時複製全部結果。再次點擊 OCR 或按 Esc 返回編輯，點擊其他標注工具可直接退出劃詞並切換工具。上方複製、保存和貼圖按鈕繼續按截圖功能執行。點擊 **QR** 查看單行結果，點擊「複製」複製完整內容，Esc 收起結果。識別模式中的快捷鍵優先作用於文字或識別結果。

識別在本機完成，使用本地增強引擎自動識別中英文，不提供引擎或識別語言選項；識別失敗時會提示，可再次嘗試。介面語言與識別語言相互獨立。OCR 劃詞允許在字符框邊緣附近按下滑鼠，拖動時吸附最近文字。

點擊 **譯** 後可選擇服務和語言。按住「原位」查看原圖，放開即可恢復譯文。

原位模式匯出譯文與標註，對照模式匯出原圖與標註。

原位覆蓋按照文字區域周圍的背景顏色填充，再將譯文縮放排入原區域，適合常見淺色/深色界面和純色文字背景；復雜圖片背景、旋轉文字及特別密集的排版可能無法無痕還原背景。原圖始終保留，切換顯示不會修改源像素。

「首選項 → 常規 → 翻譯服務」預設使用必應網頁翻譯，也可選擇 Google、MyMemory 或 Microsoft Azure。必應和 Google 使用各自的網頁接口，無需用戶配置密鑰，網頁接口可能限流或變更。選擇 Microsoft Azure 時，先填寫 Azure Translator 資源的密鑰和區域（全局 Translator 資源的區域可留空）。密鑰由 Windows 按當前用戶加密保存在本機。[微軟接入文檔](https://learn.microsoft.com/en-us/azure/cognitive-services/translator/quickstart-translator)

MyMemory 無需注冊或配置密鑰，使用時在翻譯欄手動選擇源語言。匿名額度為每天 5,000 字符，程序按單次最多 500 個 UTF-8 字節分段，並在額度用盡時提示。[額度說明](https://mymemory.translated.net/doc/usagelimits.php) · [API 文檔](https://mymemory.translated.net/doc/spec.php)

首選項設置預設翻譯服務。截圖後也可以點擊翻譯欄上的服務名稱切換本次截圖的服務，程序用已識別的文字重新翻譯。

雲端翻譯會將辨識出的文字送到所選服務。使用本機模型時請確認推論在本機完成。

### 貼圖

截圖選區確定後按 F3，直接將當前選區（包含標注及當前顯示的譯文）貼到桌面。未打開截圖時，F3 可恢復隱藏貼圖或貼出新複製的內容。截圖、剪貼板圖片和文字生成的貼圖都進入同一份貼圖歷史。關閉貼圖後，繼續按 F3 會按創建時間從新到舊逐張恢復。

滾輪縮放時，貼圖左上角會短暫顯示相對於原圖的比例。普通貼圖縮放範圍為 10%–500%，同時受首選項中的最大窗口尺寸限制。

拖動貼圖移動位置，滾輪縮放，Ctrl+滾輪調整透明度，Ctrl+0 恢復原始大小。右鍵菜單提供複製、保存、識別及貼圖管理功能。

## 界面語言

首次啟動預設跟隨 Windows 顯示語言。可在「首選項 → 常規 → 顯示語言」選擇跟隨系統、English、簡體中文、繁體中文、日本語、한국어、Français、Deutsch 或 Español，切換後即時生效。未支持的系統語言使用英文，舊版保存的語言選擇保持不變。界面語言與 OCR 識別語言、翻譯方向相互獨立；增強 OCR 仍以中英文日常識別為主。

所有界面語言資源隨程序離線附帶，不需要下載語言包或調用翻譯服務。

## 首選項與數據

界面采用 Windows 11 風格的側邊導航、圓角設置卡片和矢量線條圖標，自動跟隨 Windows 的淺色 / 深色模式，運行中切換無需重啟。預設托盤圖標單獨跟隨任務欄的明暗設置；也可繼續選擇彩色或自定義圖標。

首選項支持主題色、界面字體、放大鏡、自動選區、截圖動作、貼圖行為、保存路徑、文件名模板、快捷鍵與沖突提示等設置，修改後即時保存。

托盤右鍵 →「幫助」可查看項目來源，並直接點擊 GitHub 倉庫地址或問題反饋鏈接；「更新」頁提供發布版本入口。

| 數據 | 預設位置 / 行為 |
| --- | --- |
| 設置 | `%APPDATA%\SnipLite\settings.json`，可在首選項中遷移 |
| 應用日志 | `%LOCALAPPDATA%\SnipLite\app.log`，日志級別可配置 |
| 異常日志 | `%TEMP%\SnipLite\error.log` |
| 截圖文件 | 預設通過複製或手動保存輸出，自動保存可在首選項中開啟 |
| 截圖及貼圖歷史 | 當前運行會話內保留，退出後不恢復 |

## 問題回報

歡迎透過 [GitHub Issues](https://github.com/GxDongV/SnipLite/issues) 回報問題或提出功能建議。反饋時請提供程序版本、Windows 版本、屏幕縮放比例、復現步驟和相關日志；截圖可僅保留與問題有關的區域。

## 許可證與致謝

目前公開版本採用 [MIT 授權條款](../LICENSE)。

二維碼與條碼解碼使用 [ZXing.Net](https://github.com/micjahn/ZXing.Net)，相關依賴聲明見 [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)。增強 OCR 使用 [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) 與 PP-OCRv6 Small。

SnipLite 與 Snipaste 沒有隸屬關系；Snipaste 名稱及其相關權利歸原權利人所有。

## Star 成長紀錄

<a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="680" alt="GxDongV/SnipLite · Star 成長紀錄">
  </picture>
</a>
