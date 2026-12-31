# sam11 · M4 개발 인수인계

**Phase 1 진행 중 · 2026-12-31** — M4에서 M-7, M-8, M-10과 M-1 ZIP 대조를 완료했다. [검증표](docs/MANUAL_TEST_CHECKLIST.md)에 결과를 남겼다. Windows 잔여 시험은 보류한다. 원본과 분리한 사본이 이미 있으므로 재추출하지 않는다.

M-2 진행 중. Rosetta 2와 CrossOver 26.3.0 체험판의 Sam11-M4 보틀에 본편과 PK 1.0.0.0 설치를 확인했다. 설치를 반복하지 않는다. 정식 런처에서 두 번 동일 오류로 차단됐다. 같은 설정으로 반복 실행하지 않는다.

1. [설치 안내](https://support.codeweavers.com/getting-started/installing-an-unlisted-application)에 따라 전용 보틀의 기본 그래픽 설정으로 읽기 전용 본편 설치 디스크의 setup.exe, 같은 보틀에서 PK의 setup.exe 순으로 시험한다. 두 CAB를 모은 본편 설치 방법은 검증표 참조.
2. 정상 인증에 필요한 원본 플레이 디스크는 [드라이브 연결 안내](https://support.codeweavers.com/en_US/mapping-a-drive-or-external-volume)를 참고한다. 이미지로 인증 가능한지는 미확인이다. 거부되면 정확한 오류를 기록하고 중단한다. 업데이트와 한글 패치는 출처와 판본을 확인한 뒤 적용한다.
3. M-2 통과 후 M-9를 진행한다. Phase 1 종료 후 시험 저장으로 경로를 확정하고 게임 종료 후 빈 복제 환경에서만 M-3을 진행한다.

## 재현 절차

1. [README](README.md)의 복제 및 실행 명령으로 Chrome에서 lab/index.html을 연다. [구현 계획](docs/IMPLEMENT.md)과 [검증표](docs/MANUAL_TEST_CHECKLIST.md)의 M-7, M-8, M-10을 진행한다. macOS와 Chrome 버전, 디스플레이 배율, WebGL 2 동작과 2배 PNG 크기를 기록한다. 자동 시험만 Node.js와 별도 의존성이 필요하다.
2. 공통 코드는 lab/render.js의 WebGL 2 셰이더, lab/app.js의 창 공유와 입력 처리, tests/lab.cjs의 회귀 시험이다. 현재 보정은 별도 미리보기로 표시하고 조작은 원래 게임 창에서 한다. 원격 서버는 쓰지 않는다.
3. 게임을 시험할 때는 보유한 본편과 PK 설치 미디어 및 인증 수단을 준비한다. Windows San11 설치 폴더 전체는 버전과 한글 환경 비교용으로 선택 사항이다. 단순 복사 실행은 미검증이다. CrossOver 새 전용 보틀에서 보정 없이 설치, 인증, 한글, 영상, 새 게임 한 턴과 재실행을 확인한다. 이후 M-9를 시험한다. 실패해도 공통 도구 개발은 계속할 수 있다.
4. 기존 세이브를 이어갈 때만 San11-Saves.zip을 개인 경로로 옮긴다. 게임 설치 폴더와 저장 폴더 이름이 모두 San11이므로 분리한다. M-1 검증 후 시험 저장으로 실제 경로를 찾고 게임을 종료한 다음 빈 복제 환경에서만 M-3을 진행한다.

## 개인 파일 이전과 검증

Git 저장소 밖의 별도 폴더에 San11-Windows.zip, San11-Saves.zip, SHA256SUMS.txt를 모은다. ZIP에는 각각 이름이 같은 San11 폴더가 있다. 두 ZIP을 같은 위치에 풀지 않는다. 아래 명령은 전송한 파일이 있는 폴더에서 실행한다. 두 파일의 검증이 모두 통과하고 새 디렉터리를 만들 수 있을 때만 추출한다.

~~~sh
shasum -a 256 -c SHA256SUMS.txt &&
  mkdir game-copy save-copy &&
  ditto -x -k San11-Windows.zip game-copy &&
  ditto -x -k San11-Saves.zip save-copy
~~~

game-copy/San11은 설치된 파일의 사본이다. Windows 레지스트리, 설치 디스크, 인증 수단은 포함하지 않는다. save-copy/San11은 세이브와 사용자 데이터다. 새 보틀로 옮길 때는 원본 ZIP을 유지한다. 인증이나 설치가 막히면 정확한 오류를 기록하고 합성 화면으로 공통 기능을 계속 개발한다.

## Windows 시험 결과와 보류 항목

Chrome 159에서 S11PKLauncher.exe의 플레이 버튼으로 한글 게임을 실행했다. 1682×1076 창에서 건업 → 허창 → 계 → 건업 이동이 보였다. 1배 좌우 비교와 2배 전체 보정(3364×2152)을 확인했다. 선명도 42, 명암 +8, 채도 +12다. Windows M-9의 30초씩 3회 반복 이동과 두 가지 공유 종료는 보류했다. M4에서 새로 측정한다. GPU 속도와 입력 지연, Mac 실기 결과는 미측정이다.

## Windows에서 확인한 내용

- 삼국지 11 PK의 San11PK.exe 버전은 1.1.1.0이며 Direct3D 9 참조가 있다. Windows에서 한글 메뉴와 대사를 확인했다. Mac에서의 인증과 한글 표시는 미확인이다.
- 별도 보관한 San11-Saves.zip을 풀어 번호 슬롯 26개와 보조 파일 3개 모두 원본과 SHA-256이 일치함을 확인했다. Mac에서 전송 후 아래 명령으로 ZIP 자체의 해시를 비교한다.

~~~sh
shasum -a 256 San11-Saves.zip
~~~

기대값은 `c1d1a89ce09a8530242a68602f4b324cccdba0d48cf6df0b9e31b59242d4b5ca`이다.

## 작업 방식

한국어로 소통한다. DocAtlas 스킬 6종, ctxbin과 브랜치 확장, Codex 에이전트 6종이 포함되어 있다. package.json의 name은 sam11이다. 기존 ctxbin 기록은 이전 시점의 사본이다.

문서를 먼저 갱신하고 작업 단위마다 검증 후 커밋하고 푸시한다. 작업을 넘길 때 이 파일에 완료한 일, 미검증 사항, 다음 시험을 갱신한다. 공개 저장소에 게임, 패치, 세이브, 인증 정보나 개인 경로를 넣지 않는다. 디스크 인증은 우회하지 않는다.

### M-2 최신 재개 지점

두 CAB가 있는 보틀 내부 Sam11Source에서 일본어로 본편 설치를 완료했다. SAN11PK를 읽기 전용으로 연결한 후 LANG과 LC_ALL을 ja_JP.UTF-8로 지정해 explorer.exe /desktop=Sam11PKInstall,1024x768에서 PK setup.exe를 시작했다. 보틀 내부 sam11-pk-install.log를 로컬에서만 확인한다. PK 설치 완료. E에 SAN11PK, F에 SAN11GAME 읽기 전용 볼륨을 연결했다. 재부팅 후에는 다시 마운트 여부를 확인한다. 일본어 환경에서 Sam11PK 가상 데스크톱 1024×768로 S11PKLauncher.exe를 실행했다. 업데이트 및 한글 패치, 인증, 게임 실행, 세이브 이전은 미검증이다.

첫 플레이 선택 후 San11PK.exe가 시작됐으나 디버거 감지 오류로 차단됐다. 진단 옵션을 빼고도 같은 오류가 재현됐다. 복제본에서 1.1.1 업데이트 후에도 동일 오류를 확인했다. 기존 설치와 세이브는 유지한다.

### 최신 시험 보틀

Sam11-M4는 PK 1.0 보존용이다. 이후 시험은 Sam11-M4-PKTest의 1.1.1.0에서 진행한다. 보유 업데이트 적용을 완료했으므로 재실행하지 않는다. 일본어 가상 데스크톱에서 플레이 선택 후 동일한 디버거 감지 오류가 재현됐다. M-2는 차단 상태다. 다음은 CodeWeavers에 해당 디스크판 지원 여부와 권장 설정을 확인하는 것이다. 새 근거 없이 반복 실행하지 않는다. 기존 세이브는 가져오지 않았다.
