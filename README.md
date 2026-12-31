# sam11

삼국지 11 PK를 보유한 사용자가 M4 Mac에서 기존 세이브를 이어 하고 화면 품질을 개선하기 위한 프로젝트입니다. 앞으로 M4에서 개발하며 Windows PC나 원격 서버를 켜 둘 필요가 없습니다. 게임, 패치, 세이브는 포함하지 않습니다.

## Windows에서 바로 시험하기

1. 저장소를 복제한 뒤 [lab/index.html](lab/index.html)을 로컬 Chrome에서 엽니다. 게임과 별도 빌드 없이 합성 화면이 나타납니다.
2. 아래 슬라이더로 왼쪽 원본과 오른쪽 보정을 비교합니다. 선명도, 명암, 채도를 조절하거나 **보정 끄기**로 차이를 확인합니다. 출력 배율은 저장 해상도에 적용됩니다. 미리보기는 창에 맞춰 표시합니다.
3. **이미지 열기**로 PNG, JPEG, WebP를 불러옵니다. 저장하면 비교 경계와 무관하게 전체 보정본이 PNG로 내려받아집니다. 출력은 불투명하며 최대 약 829만 픽셀입니다.
4. 게임을 창 모드에서 실행한 뒤 **창 선택**으로 게임 창 하나만 공유합니다. 조작은 원래 게임 창에서 합니다. 공유 중에는 파일 저장을 막습니다. **공유 중지**로 이전 이미지에 돌아갑니다.

첫 버전은 별도 미리보기입니다. 게임 실행 파일, 렌더링 해상도와 입력을 수정하지 않습니다. 브라우저가 창 유형을 확인하지 못하면 공유를 종료합니다. Windows Chrome에서 게임 창 공유와 1배 및 2배 지도 표시를 확인했습니다. 장시간 성능과 Mac 호환성은 미검증입니다.

### 개발용 자동 시험

Node.js와 Chrome이 설치된 환경에서 실행합니다. 테스트 의존성은 Git에서 제외된 local 폴더에 둡니다.

~~~sh
npm install --prefix local --ignore-scripts playwright-core@1.66.1
# macOS
NODE_PATH="$PWD/local/node_modules" node tests/lab.cjs
# 실제 Chrome 창에서 기본 그래픽 설정으로 재검사
HEADED=1 NODE_PATH="$PWD/local/node_modules" node tests/lab.cjs
~~~

~~~powershell
# Windows에서 위 npm 설치 후
$env:NODE_PATH = (Resolve-Path local/node_modules).Path
node tests/lab.cjs
~~~

## M4에서 이어가기

공통 도구 개발에는 Git 저장소와 Chrome만 있으면 됩니다. Windows 잔여 시험은 보류하고 M4에서 새로 검증합니다. 게임 실행 호환성은 미확인입니다.

~~~sh
git clone https://github.com/superlucky84/sam11.git
cd sam11
git log -1 --oneline
cat handsoff.md
open -a "Google Chrome" lab/index.html
~~~

1. Codex에서 sam11 폴더를 엽니다. 프로젝트 에이전트를 사용하려면 내용을 확인한 후 프로젝트를 신뢰합니다.
2. [인수인계](handsoff.md)와 [수동 테스트](docs/MANUAL_TEST_CHECKLIST.md)를 읽습니다.
3. 시험 화면에서 배율 2×를 선택하고 PNG가 1920×1080인지 확인합니다. 게임 실행과 세이브 이전은 인수인계 문서의 별도 절차를 따릅니다.
4. Node.js와 npm이 있으면 저장소 루트에서 다음 두 명령으로 스킬과 문서 형식을 검사합니다.

~~~sh
npx docatlas@0.11.0 agents install --target codex --project --all --dry-run
npx docatlas@0.11.0 check docs/IMPLEMENT.md --strict
~~~

[요구사항](docs/REQUIREMENTS.md) · [설계](docs/DESIGN.md) · [DocAtlas 스킬 라이선스](DOCATLAS-LICENSE.txt)

프로젝트에 DocAtlas Kit 1.7.1의 Codex 스킬 6종이 들어 있습니다. 전역 설치본이 있으면 두 항목이 보일 수 있습니다.

[ctxbin 스킬 라이선스](CTXBIN-LICENSE.txt)
