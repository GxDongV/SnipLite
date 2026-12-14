<p align="center">
  <img src="../logo/SnipLite.png" width="64" height="64" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Windows용 오픈 소스 캡처 도구입니다. F1로 캡처하고 F3으로 화면 위에 고정하세요.</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/stargazers"><img src="https://img.shields.io/github/stars/GxDongV/SnipLite?style=flat&amp;color=E59B18" alt="GitHub stars"></a>
  <a href="https://github.com/GxDongV/SnipLite/forks"><img src="https://img.shields.io/github/forks/GxDongV/SnipLite?style=flat&amp;color=596CCB" alt="GitHub forks"></a>
  <a href="https://github.com/GxDongV/SnipLite/releases"><img src="https://img.shields.io/github/downloads/GxDongV/SnipLite/total?color=009B76" alt="GitHub release asset downloads"></a>
</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><strong>Windows x64 다운로드</strong></a> · <a href="https://github.com/GxDongV/SnipLite">GxDongV/SnipLite</a> · <a href="https://qm.qq.com/q/BTsJrR0pl">QQ 그룹 1136072662</a> · <a href="https://github.com/GxDongV/SnipLite/issues">문제 신고</a>
</p>

<!-- languages:start -->
[简体中文](../README.md) · [English](README.en.md) · [繁體中文](README.zh-TW.md) · [日本語](README.ja.md) · **한국어** · [Français](README.fr.md) · [Deutsch](README.de.md) · [Español](README.es.md)
<!-- languages:end -->

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="360" alt="스타 수 변화">
    </picture>
  </a>
</p>

## 주요 기능

- **자동 선택** — 창과 컨트롤을 감지하고 마우스 휠로 선택 범위를 조절합니다.
- **AI 번역** (`Ctrl+Alt+T`) — 전체 문맥을 반영해 이미지 위에 번역하거나 문단별로 비교합니다. 로컬 모델도 지원합니다.
- **스크롤 캡처** — 웹 페이지와 문서를 자동으로 이어 붙이고 결과를 바로 확인합니다.
- **[화면 녹화](https://github.com/GxDongV/SnipLite-ScreenRecorder)** — 녹화 플러그인을 설치하고 선택한 영역을 MP4 또는 GIF로 저장합니다.
- **주석과 고정** — 화살표, 텍스트, 모자이크를 추가하고 고정한 이미지의 크기와 투명도를 조절합니다.
- **로컬 OCR** — 이미지에서 중국어와 영어를 선택해 복사하거나 QR 코드를 읽습니다.

## 미리 보기

| 주석 | 화면 녹화 | 스크롤 캡처 |
| :---: | :---: | :---: |
| [![주석](images/sniplite-annotation-ko.png)](images/sniplite-annotation-ko.png) | [![화면 녹화](images/sniplite-recording.png)](images/sniplite-recording.png) | [![스크롤 캡처](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

## 단축키

| `F1`　캡처 | `F3`　고정 |
| :--- | :--- |
| `Ctrl+C`　이미지 복사 | `Ctrl+S`　다른 이름으로 저장 |
| `Ctrl+Alt+O`　문자 인식 | `Ctrl+Alt+Q`　QR 스캔 |

환경 설정 → 일반 → 표시 언어에서 8개 언어 중 하나를 선택하세요. 플러그인 검색에서 녹화 플러그인을 설치할 수 있습니다.

### 캡처 후 고정하기

`F1`을 누르고 강조된 창을 클릭하거나 드래그하여 영역을 선택합니다. 주석을 추가한 뒤 `F3` 또는 `Ctrl+T`를 누르면 다른 창 위에 고정됩니다.

### 정확한 크기 지정하기

선택 영역 옆의 너비 × 높이 표시를 클릭합니다. 16:9 화면을 캡처하려면 너비와 높이에 각각 `1280`, `720`픽셀을 입력하고 확인합니다. 기존 선택 영역도 조정할 수 있습니다.

### 고정 이미지 조절하기

이미지나 텍스트를 복사한 뒤 `F3`을 누릅니다. 숨긴 이미지가 있으면 먼저 복원됩니다. 휠로 확대하거나 축소하고, `Ctrl`을 누른 채 휠을 돌려 투명도를 조절합니다. `Ctrl+0`으로 원래 크기로 되돌립니다.

## 토론 및 피드백

[SnipLite QQ 그룹(1136072662)](https://qm.qq.com/q/BTsJrR0pl)에서 사용 팁과 아이디어를 나눠 보세요.

[GitHub Issues](https://github.com/GxDongV/SnipLite/issues)에서 문제를 신고하거나 기능을 제안해 주세요. SnipLite 및 Windows 버전, 화면 배율, 재현 단계와 관련 로그를 포함해 주세요. 스크린샷은 관련 부분만 잘라서 첨부해도 됩니다.

## 라이선스 및 감사의 글

v0.4.0부터 본체와 내장 스크롤 캡처 플러그인의 소스 코드에 [MPL-2.0](../LICENSE)이 적용됩니다. 플러그인 SDK, 예제 및 v0.3.40까지의 프로젝트 코드에는 기존 [MIT](../LICENSE-MIT)가 적용됩니다. [적용 범위](../NOTICE)와 [브랜드 사용 지침](../TRADEMARK.md)을 참고하세요.

QR 코드 및 바코드 인식에는 [ZXing.Net](https://github.com/micjahn/ZXing.Net)을, 향상된 OCR에는 [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR)와 PP-OCRv6 Small을 사용합니다. 관련 고지는 [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)에서 확인하세요.
