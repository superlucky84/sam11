# sam11

삼국지 11 PK를 보유한 사용자가 M4 Mac에서 기존 세이브를 이어 하고 화면 품질을 개선하기 위한 프로젝트입니다. 현재는 설계 단계입니다. 게임, 패치, 세이브는 포함하지 않습니다.

## M4에서 시작하기

1. 이 저장소를 복제하고 Codex에서 프로젝트를 엽니다. 프로젝트 에이전트를 사용하려면 내용을 확인한 후 프로젝트를 신뢰합니다.
2. [진행 기록](docs/IMPLEMENT.md)의 인수인계와 [수동 테스트](docs/MANUAL_TEST_CHECKLIST.md)를 읽습니다.
3. 보유한 설치 미디어와 인증 수단을 준비합니다. 기존 세이브는 저장소 밖에 보관합니다. 화면 보정 없이 새 게임부터 확인합니다.
4. Node.js와 npm이 있으면 저장소 루트에서 다음 두 명령으로 스킬과 문서 형식을 검사합니다.

~~~sh
npx docatlas@0.11.0 agents install --target codex --project --all --dry-run
npx docatlas@0.11.0 check docs/IMPLEMENT.md --strict
~~~

[요구사항](docs/REQUIREMENTS.md) · [설계](docs/DESIGN.md) · [DocAtlas 스킬 라이선스](DOCATLAS-LICENSE.txt)

프로젝트에 DocAtlas Kit 1.7.1의 Codex 스킬 6종이 들어 있습니다. 전역 설치본이 있으면 두 항목이 보일 수 있습니다.

## 다른 컴퓨터에서 이어가기

저장소 루트의 package.json에 있는 name과 현재 브랜치가 컨텍스트 키를 결정합니다. main의 키는 sam11/main입니다. [ctxbin과 브랜치 확장](CTXBIN-LICENSE.txt)은 프로젝트에 포함되어 있습니다. 같은 저장소 서비스에 연결할 때 개인 인증 정보는 각 기기에 따로 설정합니다.

~~~sh
git clone https://github.com/superlucky84/sam11.git
cd sam11
# 이 Mac에 아직 설정하지 않았을 때만 같은 Upstash 저장소로 초기화
npx ctxbin init
npx ctxbin ctx load
git rev-parse HEAD
~~~

불러온 커밋과 HEAD가 다르면 최신 변경을 먼저 확인합니다. 컨텍스트에 접근할 수 없는 경우 docs/IMPLEMENT.md에서 재개합니다. 세이브 백업은 개인 전송 수단으로 옮깁니다.
