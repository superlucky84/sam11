# sam11 (코드네임)

원맵 헥스 턴제 **오리지널 삼국 전략 게임** 프로젝트입니다. Unity 6으로 만들고 있습니다. 지금은 전국 지도에서 나라 살림을 하고 복양, 호로관, 연진의 세 전투를 할 수 있습니다. 브라우저에서 해 볼 수 있는 웹판은 더 고치지 않으며, Unity 전투를 확인한 뒤 지웁니다. 목표는 장수의 성격을 읽고 속이는 전략 게임을 Steam에 출시하는 것입니다.

> 이전 CrossOver + WebGL 2 화면 보정 실험 이력은 Git 히스토리(`a5196f1`)에 보존되어 있으며, 현재 저장소는 저작권 클린 오리지널 게임 MVP 개발로 피벗했습니다.

## 문서 (Doc-Driven Development)

- [인수인계 (handsoff.md)](handsoff.md)
- [요구사항 (docs/REQUIREMENTS.md)](docs/REQUIREMENTS.md)
- [규칙서 (docs/RULES.md)](docs/RULES.md)
- [설계 및 결정 기록 (docs/DESIGN.md)](docs/DESIGN.md)
- [구현 계획 (docs/IMPLEMENT.md)](docs/IMPLEMENT.md): 앞으로 할 일
- 지난 기록 (docs/history/): [웹판](docs/history/web.md), [Unity 첫 전투판](docs/history/unity-first-battle.md)
- [수동 검증표 (docs/MANUAL_TEST_CHECKLIST.md)](docs/MANUAL_TEST_CHECKLIST.md)

## 웹판 실행

~~~sh
npm install
npm run dev
~~~

## 기술 스택

- 웹판(동결): `TypeScript` + `Vite` + `React` + `Three.js` + `Vitest`. 규칙은 `src/core/`, 화면은 `src/ui/`에 나뉘어 있습니다.
- Unity판: `unity/`를 Unity 6000.3.31f1로 엽니다. 규칙 엔진은 `unity/Packages/com.sam11.core`의 순수 C#이며 `core-tests/run.sh`로 시험합니다. 전장 장면은 메뉴 `sam11 > Mac 앱 빌드`로 만들어 `unity/Build/sam11.app`으로 실행합니다. 모델은 `art/`의 Blender 코드로 만듭니다. 앞으로 할 일은 [구현 계획](docs/IMPLEMENT.md)에 있습니다.

## 문서 검증

~~~sh
npx docatlas@0.11.1 check docs/IMPLEMENT.md docs/history/*.md --strict
~~~

[DocAtlas 스킬 라이선스](DOCATLAS-LICENSE.txt) · [ctxbin 스킬 라이선스](CTXBIN-LICENSE.txt)
