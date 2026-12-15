<p align="center">
  <img src="../logo/SnipLite.png" width="80" height="80" alt="SnipLite">
</p>
<h1 align="center">SnipLite</h1>
<p align="center">Windows용 오픈 소스 캡처 도구입니다. F1로 캡처하고 F3으로 화면 위에 고정하세요.</p>
<p align="center">
  <a href="https://github.com/GxDongV/SnipLite/releases/latest"><img src="https://img.shields.io/github/v/release/GxDongV/SnipLite?color=1764dd" alt="SnipLite release"></a>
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
  <img src="images/demos/annotate-pin.gif" width="100%" alt="단계별로 번호를 붙이고 Ctrl+T로 고정한 이미지 업데이트">
  <br>
  <em>단계별로 번호를 붙이고 Ctrl+T로 고정한 이미지 업데이트</em>
</p>

## 빠른 시작

1. [**Windows x64 다운로드**](https://github.com/GxDongV/SnipLite/releases/latest) · 바로 실행하려면 <code>single.exe</code>, 설치하려면 <code>setup.exe</code>를 선택하세요. <code>portable.zip</code>은 모두 압축 해제한 후 <code>SnipLite.exe</code>를 실행하세요.
2. <kbd>F1</kbd>을 누르고 창 위에서 휠로 범위를 조절한 후 클릭하세요. 드래그로 직접 선택할 수도 있습니다.
3. <kbd>F3</kbd>으로 고정하고 왼쪽 위의 펜을 클릭해 편집하세요.

스크롤 캡처는 기본 제공됩니다. [녹화 플러그인](https://github.com/GxDongV/SnipLite-ScreenRecorder)은 환경설정의 플러그인 목록에서 설치하세요.

## 기능 시연

<table>
  <tr>
    <td width="50%" valign="top"><strong>AI 번역</strong> <kbd>Ctrl+Alt+T</kbd><br><br><a href="images/demos/translate.gif"><img src="images/demos/translate.gif" width="100%" alt="AI 번역"></a><br>이미지 위에서 번역을 읽거나 단락별로 원문과 비교하세요.</td>
    <td width="50%" valign="top"><strong>양방향 스크롤 캡처</strong> <kbd>F1</kbd> → 스크롤 캡처<br><br><a href="images/demos/scroll.gif"><img src="images/demos/scroll.gif" width="100%" alt="양방향 스크롤 캡처"></a><br>페이지 중간에서 위아래로 스크롤하며 캡처하세요.</td>
  </tr>
  <tr>
    <td width="50%" valign="top"><strong>문자 인식(OCR)</strong> <kbd>Ctrl+Alt+O</kbd><br><br><a href="images/demos/ocr.gif"><img src="images/demos/ocr.gif" width="100%" alt="문자 인식(OCR)"></a><br>영역을 지정하고 복사할 글자만 드래그해 선택하세요.</td>
    <td width="50%" valign="top"><strong>녹화 중 마우스 효과</strong> <kbd>F1</kbd> → 녹화<br><br><a href="images/demos/record.gif"><img src="images/demos/record.gif" width="100%" alt="녹화 중 마우스 효과"></a><br>포인터 궤적 6종을 미리 보고 클릭 효과로 GIF를 가져오세요.</td>
  </tr>
</table>

<details>
<summary>주석, 녹화 및 스크롤 캡처 화면 보기</summary>

| 주석 | 화면 녹화 | 스크롤 캡처 |
| :---: | :---: | :---: |
| [![주석](images/sniplite-annotation-ko.png)](images/sniplite-annotation-ko.png) | [![화면 녹화](images/sniplite-recording.png)](images/sniplite-recording.png) | [![스크롤 캡처](images/sniplite-scroll.png)](images/sniplite-scroll.png) |

</details>

## 단축키

| `F1`　캡처 | `F3`　고정 |
| :--- | :--- |
| `Ctrl+C`　이미지 복사 | `Ctrl+S`　다른 이름으로 저장 |
| `Ctrl+Alt+O`　문자 인식 | `Ctrl+Alt+Q`　QR 스캔 |

환경 설정 → 일반 → 표시 언어에서 8개 언어 중 하나를 선택하세요.

### 정확한 크기 지정하기

선택 영역 옆의 너비 × 높이 표시를 클릭합니다. 16:9 화면을 캡처하려면 너비와 높이에 각각 `1280`, `720`픽셀을 입력하고 확인합니다. 기존 선택 영역도 조정할 수 있습니다.

### 고정 이미지 조절하기

이미지나 텍스트를 복사한 뒤 `F3`을 누릅니다. 숨긴 이미지가 있으면 먼저 복원됩니다. 휠로 확대하거나 축소하고, `Ctrl`을 누른 채 휠을 돌려 투명도를 조절합니다. `Ctrl+0`으로 원래 크기로 되돌립니다.

## 토론 및 피드백

[SnipLite QQ 그룹(1136072662)](https://qm.qq.com/q/BTsJrR0pl)에서 사용 팁과 아이디어를 나눠 보세요.

[GitHub Issues](https://github.com/GxDongV/SnipLite/issues)에서 문제를 신고하거나 기능을 제안해 주세요. SnipLite 및 Windows 버전, 화면 배율, 재현 단계와 관련 로그를 포함해 주세요. 스크린샷은 관련 부분만 잘라서 첨부해도 됩니다.

## 라이선스 및 감사의 글

v0.4.0부터 본체와 내장 스크롤 캡처 플러그인의 소스 코드에 [MPL-2.0](../LICENSE)이 적용됩니다. 플러그인 SDK, 예제 및 v0.3.40까지의 프로젝트 코드에는 기존 [MIT](../LICENSE-MIT)가 적용됩니다. [적용 범위](../NOTICE)와 [브랜드 사용 지침](../TRADEMARK.md)을 참고하세요.

QR 코드 및 바코드 인식에는 [ZXing.Net](https://github.com/micjahn/ZXing.Net)을, 로컬 OCR에는 [SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR)와 PP-OCRv6 Tiny를 사용합니다. Small은 필요한 경우 별도로 다운로드할 수 있습니다. 관련 고지는 [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)에서 확인하세요.

## GitHub 스타 추이

<p align="center">
  <a href="https://www.star-history.com/#GxDongV/SnipLite&amp;Date">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date&amp;theme=dark">
      <img src="https://api.star-history.com/svg?repos=GxDongV/SnipLite&amp;type=Date" width="100%" alt="스타 수 변화">
    </picture>
  </a>
</p>
