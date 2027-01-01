# 구현 계획

## 인수인계

현재 상태, 완료 항목, 다음 재개 지점은 [handsoff.md](../handsoff.md)에서 확인한다.

## Phase 0 — 피벗 초기화 및 Doc-Driven 설계 확정 (완료)

Refs: RQ-1, RQ-2, RQ-3, RQ-4, RQ-5, RQ-6, RQ-7, RQ-8, RQ-9, RQ-10, DC-1, DC-2, DC-3, DC-4, DC-5, DC-6, DC-7, DC-8, M-1

진입 조건은 사용자의 피벗 및 완전 초기화 결정이다. 기준 검증은 DocAtlas 엄격 검사(`docatlas check docs/IMPLEMENT.md --strict`) 통과다.

- [x] 기존 CrossOver/WebGL 실험 코드(`lab/`, `tests/lab.cjs`)를 제거한다.
- [x] 오리지널 2D 수묵화 헥스 전략 MVP의 요구사항·설계·구현 계획·수동 검증표·인수인계 문서를 작성한다.
- [x] `docatlas check docs/IMPLEMENT.md --strict`로 문서 정합성을 검증한다.

종료 조건은 4종 정본 문서와 `handsoff.md`의 정합성 확보 및 피벗 브랜치 푸시다.

Files:
- `AGENTS.md` (modified)
- `README.md` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `handsoff.md` (modified)
- `lab/app.js` (deleted)
- `lab/index.html` (deleted)
- `lab/render.js` (deleted)
- `lab/style.css` (deleted)
- `tests/lab.cjs` (deleted)

## Phase 1 — 프로젝트 스캐폴딩 & 오리지널 중원 DB·헥스 코어 (완료)

Refs: RQ-1, RQ-2, RQ-3, RQ-10, DC-1, DC-2, DC-3, M-1, M-2, M-3, M-10

진입 조건은 Phase 0 완료와 Node.js 22 환경 확보다. 기준 시험은 빈 프로젝트에서 `npm run typecheck && npm test && npm run build` 통과다.

- [x] Vite + TypeScript + React + Vitest 프로젝트 구조를 초기화한다.
- [x] Axial 헥스 좌표, 거리, 지형 이동 비용, ZOC, A* 경로 탐색, 시드 RNG(`src/core/hex.ts`, `rng.ts`, `types.ts`)를 구현한다.
- [x] 저작권 클린 오리지널 DB(`src/data/`: 중원 32×24 맵, 6도시, 4세력, 역사 장수 48명, 특기 30종 메타데이터)를 작성하고 스키마 유효성 테스트를 추가한다.

종료 조건은 코어 헥스·ZOC·DB 스키마 단위 테스트와 프로덕션 빌드 통과다.

`npm run typecheck`, `npm test`(3파일 16테스트 통과), `npm run build`(Vite 프로덕션 번들 성공)를 확인했다.

Files:
- `.gitignore` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)
- `index.html` (added)
- `package-lock.json` (added)
- `package.json` (modified)
- `src/App.tsx` (added)
- `src/core/hex.ts` (added)
- `src/core/rng.ts` (added)
- `src/core/types.ts` (added)
- `src/data/index.ts` (added)
- `src/data/officers.json` (added)
- `src/data/scenario-zhongyuan.json` (added)
- `src/data/traits.json` (added)
- `src/main.tsx` (added)
- `tests/core/data.test.ts` (added)
- `tests/core/hex.test.ts` (added)
- `tests/core/rng.test.ts` (added)
- `tsconfig.json` (added)
- `vite.config.ts` (added)

## Phase 2 — 내정·전투·화계·특기 30종 시뮬레이션 엔진 (완료)

Refs: RQ-4, RQ-5, RQ-6, RQ-7, RQ-10, DC-4, DC-5, DC-6, M-4, M-5, M-6, M-7, M-10

진입 조건은 Phase 1 완료다. 기준 시험은 결정론적 시드 기반 단위 테스트 스위트 통과다.

- [x] 10일(순) 턴 정산, 세력 행동력(AP), 도시 개발 구획 건설 및 인접 시설 흡수 합병(Lv1→3), 모병·훈련·치안·수송(`src/core/domestic.ts`)을 구현한다.
- [x] 5병과 상성, 주장+부장 부대 편성, 전법(강제 이동·범위 타격·회심), 도시 공성·점령(`src/core/combat.ts`)을 구현한다.
- [x] 화계, 화구 설치, 풍향 확산, BFS 연쇄 폭발 및 연쇄 범위 미리보기 계산(`src/core/fire.ts`)을 구현한다.
- [x] 이벤트 훅 기반 오리지널 특기 30종(`src/core/traits.ts`)과 상태 직렬화/승패 판정(`src/core/engine.ts`)을 구현한다.

종료 조건은 내정 합병, 5병과 전법, 화계 연쇄, 특기 30종 각각의 회귀 테스트 100% 통과다.

`npm run typecheck`, `npm test`(7파일 34테스트 통과), `npm run build` 통과 및 `src/core/` DOM 의존성 0건을 확인했다.

Files:
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)
- `src/core/combat.ts` (added)
- `src/core/domestic.ts` (added)
- `src/core/engine.ts` (added)
- `src/core/fire.ts` (added)
- `src/core/index.ts` (added)
- `src/core/traits.ts` (added)
- `tests/core/combat.test.ts` (added)
- `tests/core/domestic.test.ts` (added)
- `tests/core/fire.test.ts` (added)
- `tests/core/traits.test.ts` (added)

## Phase 3 — 계층형 Utility AI & 헤드리스 자동 시뮬레이션 (완료)

Refs: RQ-8, RQ-10, DC-7, M-8, M-10

진입 조건은 Phase 2 완료다. 기준 시험은 시드 고정 AI vs AI 50턴 자동 진행 테스트 통과다.

- [x] 세력 전략 → 도시 내정/출진 → 부대 전술(이동·전법·화계·집중 공격·퇴각)의 3단계 Utility AI(`src/core/ai.ts`)를 구현한다.
- [x] 다중 시드(5개 시드) AI vs AI 50턴 헤드리스 시뮬레이션에서 예외·무한루프·음수 자원·고착 버그가 없음을 검증한다.

종료 조건은 AI가 실제로 내정 건설, 출진, 전투, 도시 점령을 수행하며 시뮬레이션 테스트를 통과하는 것이다.

5개 시드 × 50턴(총 1,000 세력 턴) 헤드리스 시뮬레이션이 3.6초 내에 완료되며 건설·흡수 합병·출진·전투·도시 점령 및 100% 결정론적 재현을 통과했다(`npm test` 8파일 36테스트 통과).

Files:
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)
- `src/core/ai.ts` (added)
- `src/core/engine.ts` (modified)
- `src/core/index.ts` (modified)
- `tests/core/ai.test.ts` (added)

## Phase 4 — 2D 수묵화 Canvas UI, QoL 미리보기 & AI 수묵화 에셋 (완료)

Refs: RQ-2, RQ-9, DC-2, DC-8, M-2, M-9

진입 조건은 Phase 3 완료다. 기준 시험은 로컬 개발 서버 기동 후 브라우저 콘솔 오류 0건과 첫 턴 렌더링 확인이다.

- [x] DPR 대응 2D 수묵화 헥스 맵 렌더러(카메라 팬/줌, 지형/도시/구획/부대 깃발, 화염·전법 이펙트)를 구현한다.
- [x] 이동 가능 칸·ZOC 차단·공격/전법 예상 피해·화계 연쇄 범위의 실시간 미리보기 오버레이를 구현한다.
- [x] 상단 턴/AP 바, 도시 내정/구획 합병 패널, 부대 출진 편성 모달, 부대 명령 HUD, 쾌속 AI 턴 토글, localStorage 저장/불러오기를 구현한다.
- [x] 내장 AI 이미지 생성 도구로 대표 장수 12명의 오리지널 수묵화 초상화와 한지 텍스처를 제작·연결하고, 나머지 장수는 동양풍 낙관 폴백을 적용한다.

종료 조건은 브라우저에서 새 게임 → 내정 합병 → 출진 → 전법/화계 → 턴 종료 → 저장/불러오기 전체 조작이 정상 동작하는 것이다.

`npm run typecheck`, `npm test`(8파일 36테스트), `npm run build` 통과(실제 브라우저 종단 조작은 Phase 6에서 수행).

Files:
- `docs/IMPLEMENT.md` (modified)
- `public/assets/portraits/cao_cao.jpg` (added)
- `public/assets/portraits/chen_gong.jpg` (added)
- `public/assets/portraits/guan_yu.jpg` (added)
- `public/assets/portraits/guo_jia.jpg` (added)
- `public/assets/portraits/liu_bei.jpg` (added)
- `public/assets/portraits/lu_bu.jpg` (added)
- `public/assets/portraits/xiahou_dun.jpg` (added)
- `public/assets/portraits/xun_yu.jpg` (added)
- `public/assets/portraits/yuan_shu.jpg` (added)
- `public/assets/portraits/zhang_fei.jpg` (added)
- `public/assets/portraits/zhang_liao.jpg` (added)
- `public/assets/portraits/zhao_yun.jpg` (added)
- `public/assets/textures/hanji-bg.jpg` (added)
- `src/App.tsx` (modified)
- `src/main.tsx` (modified)
- `src/ui/canvas/InkMapCanvas.tsx` (added)
- `src/ui/components/BattleLog.tsx` (added)
- `src/ui/components/CityPanel.tsx` (added)
- `src/ui/components/MarchModal.tsx` (added)
- `src/ui/components/NewGameModal.tsx` (added)
- `src/ui/components/Portrait.tsx` (added)
- `src/ui/components/TopBar.tsx` (added)
- `src/ui/components/TransportModal.tsx` (added)
- `src/ui/components/UnitPanel.tsx` (added)
- `src/ui/store.ts` (added)
- `src/ui/styles.css` (added)

## Phase 5 — Test Hardening (완료)

Refs: RQ-1, RQ-4, RQ-5, RQ-6, RQ-7, RQ-8, RQ-10, DC-1, DC-5, DC-6, DC-7, M-1, M-4, M-5, M-6, M-7, M-8, M-10

진입 조건은 Phase 4 완료다. 기준 시험은 전체 단위/시뮬레이션 테스트와 경계값 회귀 스위트 통과다.

- [x] 경계 조건(AP 0, 병량 고갈, 포위 ZOC, 맵 가장자리 강제 이동, 3중 화구 연쇄, 최후 도시 함락 시 멸망/승리, 손상된 세이브 JSON 복원 거부)을 테스트로 보강한다.
- [x] 저작권 클린 점검(타사 상표·추출 데이터 미포함 검증, 12종 초상화·한지 에셋 무결성) 및 타입/린트/빌드 무경고 상태를 확보한다.

종료 조건은 모든 자동 테스트와 빌드·클린 점검이 오류 없이 통과하는 것이다.

`npm run typecheck`, `npm test`(9파일 44테스트 통과), `npm run build` 통과를 확인했다.

Files:
- `docs/IMPLEMENT.md` (modified)
- `tests/core/hardening.test.ts` (added)

## Phase 6 — Integration Test (완료)

Refs: RQ-1, RQ-2, RQ-3, RQ-4, RQ-5, RQ-6, RQ-7, RQ-8, RQ-9, RQ-10, DC-1, DC-2, DC-3, DC-4, DC-5, DC-6, DC-7, DC-8, M-1, M-2, M-3, M-4, M-5, M-6, M-7, M-8, M-9, M-10

진입 조건은 Phase 5 완료다. 기준 시험은 새 빌드 결과물에서 브라우저 E2E 플레이와 M-1~M-10 수동 검증표 전 항목 확인이다.

- [x] 내장 브라우저(`http://127.0.0.1:4173`, 1440×900)로 새 게임 시작, 시장 Lv1 2회 건설 및 인접 흡수 합병(Lv2), 부대 출진, ZOC·전술 명령·화계 대상 지정, 턴 종료 및 AI 3세력(유비·여포·원술) 내정·합병·출진·공성 진행, 저장/새로고침/불러오기 복원을 종단 검증했다.
- [x] E2E에서 발견된 `favicon.ico` 404를 `index.html` 인라인 SVG 낙관 아이콘으로 해소하고, `docs/MANUAL_TEST_CHECKLIST.md`와 `handsoff.md`에 검증 결과와 v0.2 잔여 과제를 기록했다.

종료 조건은 M-1~M-10 검증 완료(M4 실기 항목은 미검증 표기)와 최종 푸시다.

Files:
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)
- `index.html` (modified)
