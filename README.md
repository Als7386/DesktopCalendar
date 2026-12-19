# DesktopCalendar

C# WPF로 작성한 반투명 바탕화면 달력 위젯입니다.

![달력 화면](docs/screenshot.png)

## 기능

- 항상 다른 창들 뒤, 바탕화면 위에 표시 (Win+D를 눌러도 보임)
- 날짜를 클릭해서 메모 작성 (한 줄이 한 항목으로 표시)
- 공휴일과 대체공휴일 표시 (설날·추석·부처님오신날 포함, 선거일과 임시공휴일은 제외)
- 테마 4종 (검은색, 파란색, 초록색, 보라색)
- 배경 투명도 조절, 위치와 크기 기억 및 잠금, Windows 시작 시 자동 실행

## 사용법

| 동작 | 방법 |
| --- | --- |
| 이동 / 크기 조절 | 위쪽 빈 곳을 끌기 / 가장자리를 끌기 |
| 달 넘기기 | `<` `>` 버튼 또는 마우스 휠 |
| 원하는 연도·월로 이동 | 왼쪽 위 연·월을 클릭해서 선택 |
| 메모 저장 / 취소 | `Ctrl+Enter` 또는 바깥 클릭 / `Esc` |
| 설정 | 오른쪽 위 톱니바퀴 |

메모는 `%APPDATA%\MyDesktopCalendar\memos.json`에 저장됩니다.
이전 버전의 `data.txt`는 설정 메뉴의 **이전 버전 메모 가져오기**로 불러올 수 있고,
실행 파일과 같은 폴더에 있으면 처음 실행할 때 자동으로 가져옵니다.

## 빌드

.NET 8 이상의 SDK가 필요합니다.

```powershell
dotnet publish MyDesktopCalendar -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```
