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

## Phase 7 — v0.2 코어: 잔여 이동력·다인 내정 미리보기·인사·성 발전도 (완료)

Refs: RQ-11, RQ-12, RQ-13, RQ-15, DC-12, DC-13, DC-14, DC-16, M-11, M-12, M-13, M-15

진입 조건은 Phase 6 완료와 v0.2 문서 확정이다. 기준 시험은 `npm run typecheck && npm test` 전체 통과다.

- [x] `UnitState.remainingMove`를 도입해 이동 시 경로 비용 차감, ZOC 정지 시 0 소진, 턴 시작 시 초기화를 구현하고 이동 경로 배열(`CommandVisualEvent`) 반환을 지원한다.
- [x] 내정 명령(건설·합병·모병·훈련·치안·수송)을 1~3명 장수 지정(`officerIds`)으로 확장하고, UI와 공용인 예상 효과 비교 함수(`previewDomesticAction`)를 구현한다.
- [x] 인사 명령 3종(`transfer_officer`, `reward_officer`, `search_city`)과 도시 발전도 등급 계산(`getCityDevelopmentTier`)을 구현한다.
- [x] 잔여 이동력 고갈, 다인 내정 효율 비교, 인사 명령, 성 발전도 등급 단위 테스트(`tests/core/v02-core.test.ts`)를 추가한다.

종료 조건은 기존 44개 테스트 + 신규 Phase 7 단위 테스트 100% 통과다.

`npm run typecheck`, `npm test`(10파일 48테스트 통과)를 확인했다.

Files:
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `src/core/combat.ts` (modified)
- `src/core/domestic.ts` (modified)
- `src/core/engine.ts` (modified)
- `src/core/types.ts` (modified)
- `tests/core/combat.test.ts` (modified)
- `tests/core/fire.test.ts` (modified)
- `tests/core/hardening.test.ts` (modified)
- `tests/core/hex.test.ts` (modified)
- `tests/core/v02-core.test.ts` (added)

## Phase 8 — v0.2 정통 내정·인사·출진 UX 전면 개편 & 수묵화 에셋 확충 (완료)

Refs: RQ-12, RQ-13, RQ-15, RQ-16, DC-13, DC-14, DC-16, DC-17, M-12, M-13, M-15, M-16

진입 조건은 Phase 7 완료다. 기준 시험은 `npm run typecheck && npm run build` 통과 및 전 에셋 무결성 검사 통과다.

- [x] 내장 AI 이미지 생성으로 `castle_lv1.jpg`·`castle_lv2.jpg`를 제작하고, 이미지 생성 일일 할당량 소진으로 인해 `castle_lv3.svg`(수묵화 대성 일러스트) 및 36명 비AI 장수용 병과/성향별 수묵화 SVG 흉상(`scholar`·`cavalry`·`general`) + 낙관 스탬프·`onError` 폴백(`Portrait.tsx`)을 구현해 48명 전 장수가 초상화로 표시되도록 구성했다(DC-16·DC-17 반영).
- [x] 자동 실행을 제거하고 장수 1~3명 직접 선택, 능력치 정렬, 큰 초상화(52px), 1인 예상 효과 개별 비교 및 조합 실시간 미리보기(`previewDomesticAction`)를 갖춘 정통 내정·구획 건설·인사 모달(`DomesticModal.tsx`, `PersonnelModal.tsx`)을 구현했다.
- [x] 출진 편성 모달(`MarchModal.tsx`)을 큰 초상화, 능력치/병과적성 정렬, 주장/부장1/부장2 시각 슬롯, 전투력/이동력/전법/특기 미리보기 UI로 전면 개편하고, 도시 패널(`CityPanel.tsx`)에 발전도별 성곽 일러스트와 구획별 상세 상태, 부대 패널(`UnitPanel.tsx`)에 잔여 이동력 표시 및 이동 차단을 반영했다.

종료 조건은 모든 도시에서 초상화가 풍부하게 노출되고 내정·인사·출진 전 명령을 장수 선택+비교 UI로 실행할 수 있는 것이다.

`npm run typecheck` 및 `npm run build` 무오류 통과를 확인했다.

Files:
- `public/assets/cities/castle_lv1.jpg` (added)
- `public/assets/cities/castle_lv2.jpg` (added)
- `public/assets/cities/castle_lv3.svg` (added)
- `src/App.tsx` (modified)
- `src/ui/components/CityPanel.tsx` (modified)
- `src/ui/components/DomesticModal.tsx` (added)
- `src/ui/components/MarchModal.tsx` (modified)
- `src/ui/components/PersonnelModal.tsx` (added)
- `src/ui/components/Portrait.tsx` (modified)
- `src/ui/components/UnitPanel.tsx` (modified)
- `src/ui/store.ts` (modified)
- `src/ui/styles.css` (modified)

## Phase 9 — v0.2 2.5D 지형 굴곡·줌 LOD 병사 군집·이동/돌격 애니메이션 & 성장형 성 렌더링 (완료)

Refs: RQ-14, RQ-15, DC-15, DC-16, M-14, M-15

진입 조건은 Phase 8 완료다. 기준 시험은 `npm run typecheck && npm run build` 통과다.

- [x] `InkMapCanvas.tsx`를 단일 맵 2.5D 사선 투영(`Y_TILT = 0.78`), 단차/절벽 입체 측면 및 음각 하천 표현, Back-to-Front Painter's Algorithm, 뷰포트 프러스텀 컬링(대형 전도 확장 대비)으로 업그레이드하고 `requestAnimationFrame` 기반 경로 보간 행군 애니메이션과 흙먼지 파티클을 구현했다.
- [x] 공격·전법·돌격 시 가속 돌진, 충돌 화면 흔들림, 타격/화염 파티클, 떠오르는 피해 숫자 팝업, 장수 수묵화 컷인 배너를 구현했다.
- [x] 광역 줌(`0.42x ~ 2.40x`)과 `camera.zoom >= 1.10`에서 병력 규모에 비례한 병종별 병사 군집(LOD)을 렌더링하고, 발전도(Lv1 소성 → Lv2 중성 → Lv3 대성)에 따라 성벽·망루·누각 디테일이 달라지는 2.5D 성곽 렌더링을 구현했다.

종료 조건은 확대/축소 LOD 전환, 경로 이동 애니메이션, 돌격/전법 연출, 3단계 성곽 외형이 60fps 수준으로 부드럽게 동작하는 것이다.

`npm run typecheck`, `npm run build` 및 실브라우저(`143% · 병사 군집 뷰`) 시각 검증을 완료했다.

Files:
- `src/ui/canvas/InkMapCanvas.tsx` (modified)
- `src/ui/styles.css` (modified)

## Phase 10 — v0.2 Test Hardening (완료)

Refs: RQ-11, RQ-12, RQ-13, RQ-14, RQ-15, RQ-16, DC-12, DC-13, DC-14, DC-15, DC-16, DC-17, M-11, M-12, M-13, M-14, M-15, M-16

진입 조건은 Phase 9 완료다. 기준 시험은 전체 단위/AI 50턴 시뮬레이션/경계값 회귀 테스트 통과다.

- [x] 다중 분할 이동 후 잔여 이동력 초과 차단, ZOC 진입 후 추가 이동 차단, 다인 내정 중복 장수/정원 초과/행동완료 장수 거부, 포상 충성 상한 100, 구버전 세이브 호환(`remainingMove` 마이그레이션) 경계 테스트를 보강했다.
- [x] 12종 AI 초상화 + 3단계 성곽 일러스트(`castle_lv1.jpg`, `castle_lv2.jpg`, `castle_lv3.svg`) 파일 무결성 및 전체 `src/` 저작권 클린 감사를 갱신·통과했다.

종료 조건은 모든 자동 테스트와 프로덕션 빌드 무오류 통과다.

`npm run typecheck`, `npm test`(10파일 49테스트 통과), `npm run build` 무오류 통과를 확인했다.

Files:
- `tests/core/hardening.test.ts` (modified)

## Phase 11 — v0.2 Integration Test (완료)

Refs: RQ-11, RQ-12, RQ-13, RQ-14, RQ-15, RQ-16, DC-12, DC-13, DC-14, DC-15, DC-16, DC-17, M-11, M-12, M-13, M-14, M-15, M-16

진입 조건은 Phase 10 완료다. 기준 시험은 새 빌드 결과물(`vite preview`)에서 실브라우저 E2E 검증 통과다.

- [x] 실브라우저(`1440×900`, `vite preview`)에서 ① `진류` 등 6도시 초상화(AI 초상화 + 아키타입 SVG 흉상) 노출, ② 내정 모달 장수 1~2명 선택·능력치 정렬·개별/조합 예상치 비교 및 실행, ③ 인사 모달 탐색 실행, ④ 출진 모달 큰 초상화·정렬·주장/부장 슬롯 및 출진, ⑤ 부대 패널 잔여 이동력(`24/24`) 표시 및 턴 종료 후 AI 턴 진행(`196년 1월 중순 · 2턴`), ⑥ `143% · 병사 군집 뷰` 확대 줌 LOD 병사 군집과 2.5D 지형 굴곡·Lv1/Lv2 성곽 렌더링을 종단 검증했다.
- [x] E2E 중 확인된 이미지 로딩 안정성 강화를 위해 `Portrait.tsx`의 `loading="lazy"` 제거 및 `onError` SVG 폴백을 적용하고, `docs/MANUAL_TEST_CHECKLIST.md`, `docs/IMPLEMENT.md`, `handsoff.md`에 결과를 기록한 뒤 `docatlas check --strict` 통과 후 푸시한다.

종료 조건은 M-11~M-16 검증 완료(M4 실기 항목은 미검증 표기)와 최종 푸시다.

Files:
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)

## Phase 12 — v0.3 전장 부대 대표장수 초상화 & 목표 설정(거점 공략·부대 섬멸·장애물 자동 교전) (완료)

Refs: RQ-17, RQ-18, DC-18, DC-19, M-17, M-18

진입 조건은 Phase 11 완료와 v0.3 문서 확정이다. 기준 시험은 `npm run typecheck && npm test && npm run build` 통과다.

- [x] `UnitState.order`(`attack_city` | `destroy_unit`) 타입과 순수 엔진 모듈 `src/core/orders.ts`(`executeUnitOrder`, `runFactionOrderedUnits`)를 구현해, 출진 시 목표 방향 스폰·즉시 임무 수행, 턴 종료 시 미행동 목표 부대 자동 행군, 경로상 조우한 적 부대(장애물) 자동 교전(전법/일반 공격), 목표 달성 시 자동 해제를 지원한다.
- [x] `MarchModal.tsx`에 출진 목표 선택(수동 지휘 / 거점 공략 / 부대 섬멸) UI를 추가하고, `UnitPanel.tsx`에 현재 목표 배지·목표 변경/해제·즉시 임무 수행 버튼, `store.ts`에 출진 부대 자동 선택을 구현했다.
- [x] `InkMapCanvas.tsx`에 초상화 이미지 캐시와 Canvas 수묵화 흉상 폴백을 도입해 모든 야전 부대 옆에 주장 초상화 프레임을 렌더링하고, 선택 부대의 목표 지점까지 점선 작전선·목표 표식 및 음영 산봉우리/하천 디테일을 강화했다.

종료 조건은 출진 부대 옆 주장 초상화 렌더링과 거점 공략/부대 섬멸/장애물 자동 교전 전 흐름이 오류 없이 동작하는 것이다.

`npm run typecheck`, `npm test`(11파일 53테스트 통과), `npm run build` 무오류 통과를 확인했다.

Files:
- `docs/DESIGN.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `src/core/combat.ts` (modified)
- `src/core/engine.ts` (modified)
- `src/core/index.ts` (modified)
- `src/core/orders.ts` (added)
- `src/core/types.ts` (modified)
- `src/ui/canvas/InkMapCanvas.tsx` (modified)
- `src/ui/components/MarchModal.tsx` (modified)
- `src/ui/components/UnitPanel.tsx` (modified)
- `src/ui/store.ts` (modified)

## Phase 13 — v0.3 Test Hardening & Integration Test (완료)

Refs: RQ-17, RQ-18, DC-18, DC-19, M-17, M-18

진입 조건은 Phase 12 완료다. 기준 시험은 신규 목표/장애물 자동 교전 단위·경계 테스트와 실브라우저 E2E 검증 통과다.

- [x] `tests/core/orders.test.ts`에 거점 공략 자동 행군·턴 종료 자동 진군, 경로상 조우한 타국 부대 장애물 자동 교전, 특정 적 부대 추적·섬멸 후 목표 해제, 아군 목표 거부 및 구버전 세이브 `order: null` 마이그레이션 테스트를 추가했다.
- [x] 실브라우저(`vite preview`, 1440×900)에서 허창 → `수춘 거점 공략` 목표 출진, `조조 부대` 자동 행군·자동 선택, `174% · 병사 군집 뷰`에서 부대 옆 주장 초상화 프레임·점선 작전선·AI 적 부대(`관평`·`조운`) 초상화·2.5D 지형 렌더링 및 턴 2 전환을 종단 검증했다.

종료 조건은 전체 자동 테스트(`npm test`), `docatlas check --strict`, 실브라우저 E2E 통과와 푸시다.

Files:
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)
- `tests/core/combat.test.ts` (modified)
- `tests/core/orders.test.ts` (added)

## Phase 14 — v0.4 Three.js 3D 수묵 산수 지형 & HD-2D 전장 렌더러 (완료)

Refs: RQ-19, DC-20, M-19

진입 조건은 Phase 13 완료와 v0.4 문서 확정이다. 기준 시험은 `npm run typecheck && npm test && npm run build` 통과다.

- [x] `three`, `@types/three`를 설치하고 `src/ui/canvas/terrain3d.ts`에 연속 3D 하이트맵 샘플러(산맥 능선 fBm·계곡·하천 침식·도로/도시 평탄화), 수묵 산수 버텍스 컬러 메쉬, 애니메이션 수면 셰이더, `InstancedMesh` 3D 소나무 숲, 발전도별(Lv1~3) 3D 성곽·관문·개발 구획 시설 빌더를 구현했다.
- [x] `src/ui/canvas/InkMap3DCanvas.tsx`에 팬/줌/회전 3D 카메라, 레이캐스팅 헥스 피킹, 지형 밀착 헥스 격자·이동 범위·ZOC·작전선, HD-2D 부대 병사 군집·주장 초상화 빌보드 스프라이트, 3D 행군/돌격/화염 파티클·피해 팝업·컷인 배너를 구현했다.
- [x] `src/App.tsx`와 `src/ui/canvas/InkMapCanvas.tsx`에 기본 3D 수묵 산수 렌더러 및 `3D 산수화 / 2D 평면` 즉시 전환(WebGL 미지원 시 자동 폴백)을 연동했다.

종료 조건은 `src/core/` 무변경 상태에서 3D 지형·성곽·부대·초상화·작전선·상호작용이 타입 오류 및 빌드 오류 없이 동작하는 것이다.

`npm run typecheck`, `npm test`(11파일 53테스트 통과), `npm run build` 무오류 통과를 확인했다.

Files:
- `docs/DESIGN.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `package-lock.json` (modified)
- `package.json` (modified)
- `src/App.tsx` (modified)
- `src/ui/canvas/InkMap3DCanvas.tsx` (added)
- `src/ui/canvas/InkMapCanvas.tsx` (modified)
- `src/ui/canvas/terrain3d.ts` (added)

## Phase 15 — v0.4 Test Hardening & 3D Integration Test (완료)

Refs: RQ-19, DC-20, M-19

진입 조건은 Phase 14 완료다. 기준 시험은 전체 단위 테스트(`npm test`), 저작권/엔진 경계 검증, 실브라우저 WebGL 3D E2E 통과다.

- [x] `tests/core/hardening.test.ts` 및 전체 스위트(`npm test`, 11파일 53테스트)로 `src/core/`의 DOM/Three.js 무의존성과 기존 기능 회귀 없음을 확인했다.
- [x] 실브라우저(`vite preview`, 1440×900)에서 3D 수묵 산수 지형(연속 산맥 굴곡·계곡 하천·3D 소나무 숲 그림자·3D 성곽), 카메라 확대(`129%~157%`)/회전, 허창 → `수춘 거점 공략` 목표 출진(3D 기병 군집·주장 초상화 빌보드·3D 점선 작전선), `3D ↔ 2D` 전환을 종단 검증하고 문서·체크리스트를 동기화했다.

종료 조건은 M-19 검증 완료(M4 실기 항목은 미검증 표기), `docatlas check --strict` 통과 및 최종 푸시다.

Files:
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)

## Phase 16 — v0.5 턴 조작 개편: 직접 명령 우선, 나머지는 자동 진행 (완료)

Refs: RQ-20, RQ-21, DC-21, DC-22, M-20

진입 조건은 사용자의 조작 방식 결정과 규칙서 1장 작성이다. 기준 시험은 `npm run typecheck && npm test && npm run build` 통과다.

- [x] `UnitState.moveOrigin`, `undo_move`, 턴당 이동 한 번 제한을 넣고 출진 직후의 자동 행군을 없앴다.
- [x] [진행] 때 직접 명령하지 않은 부대만 목표를 따르게 하고, 목표에 아군 거점 입성과 지정한 칸 이동을 더했다.
- [x] 자동 행군이 여러 턴의 실제 이동 비용을 따라가게 하고, 멈출 칸과 교전 여부를 미리 계산하는 함수를 추가했다.
- [x] 화면에서 `턴 종료`를 `진행`으로 바꾸고 부대 상태 집계, 지도에서 목표 정하기, 이동 취소, 멈출 칸 표시를 2D와 3D 지도에 넣었다.

종료 조건은 규칙서 RL-101~RL-112가 시험이나 실브라우저로 확인되는 것이다.

Files:
- `docs/RULES.md` (added)
- `docs/REQUIREMENTS.md` (modified)
- `docs/DESIGN.md` (modified)
- `src/core/types.ts` (modified)
- `src/core/hex.ts` (modified)
- `src/core/combat.ts` (modified)
- `src/core/domestic.ts` (modified)
- `src/core/orders.ts` (modified)
- `src/core/engine.ts` (modified)
- `src/ui/labels.ts` (added)
- `src/ui/store.ts` (modified)
- `src/App.tsx` (modified)
- `src/ui/components/TopBar.tsx` (modified)
- `src/ui/components/UnitPanel.tsx` (modified)
- `src/ui/components/MarchModal.tsx` (modified)
- `src/ui/canvas/InkMapCanvas.tsx` (modified)
- `src/ui/canvas/InkMap3DCanvas.tsx` (modified)

## Phase 17 — v0.5 Test Hardening & Integration Test (완료)

Refs: RQ-20, DC-21, M-20

진입 조건은 Phase 16 완료다. 기준 시험은 전체 자동 시험과 실브라우저 조작 확인이다.

- [x] `tests/core/turn-control.test.ts`에 직접 명령 우선, 목표 유지, 이동 취소, 부대 집계, 미리보기 일치, 도시 30개 구간 길 찾기 시험 12건을 추가했다.
- [x] 계약이 바뀐 시험 두 건(출진 즉시 행군, 한 턴에 나눠 이동)을 새 규칙에 맞게 고쳤다.
- [x] 실브라우저(1440×900)의 2D와 3D 지도에서 출진, 이동, 이동 취소, 지도에서 목표 정하기, 진행을 차례로 확인했다.
- [x] 시드 3개로 AI끼리 48차례를 진행해 이전 버전과 결과가 같음을 확인했다.

종료 조건은 전체 시험과 `docatlas check --strict` 통과 및 푸시다.

Files:
- `tests/core/turn-control.test.ts` (added)
- `tests/core/orders.test.ts` (modified)
- `tests/core/v02-core.test.ts` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)
- `README.md` (modified)
- `AGENTS.md` (modified)

## Phase 18 — 웹판 시험: 장수의 기질과 대응 태세 (완료, 재미 확인은 Phase 20으로 옮김)

Refs: RQ-20, RQ-24, RQ-29, DC-21, DC-28, DC-32, M-24, M-29

진입 조건은 규칙서 9장 확정이다. 새 엔진을 만들기 전에 기질이 정말 재미있는지 웹판에서 싸게 확인한다.

- [x] 장수 48명에게 기질을 하나씩 정해 `src/data/`에 넣고 화면에 표시한다.
- [x] 대응 태세 세 가지와 약점, 기질에 따른 기본 태세, 싸워서 적장의 기질을 알아내는 규칙을 넣는다.
- [x] 적이나 아군이 무너질 때, 공격을 버틸 때, 전법이 통할 때 기질에 따라 기력이 오르내리게 한다.
- [x] 공격 미리보기와 AI가 예상 태세만 쓰게 하고, 부대 창에서 태세를 정하게 한다.
- [x] 자동 부대의 쫓기, 지키기, 물러나기, 멈추기 판단에 기질을 반영한다.
- [x] 진행하기 전에 부대마다 무엇을 왜 할지 한 줄로 보여 준다.
- [x] 기질마다 판단이 다른지, 직접 명령이 그대로 지켜지는지, 미리보기가 결과와 같은지 시험한다.

종료 조건은 사용자가 직접 해 보고 기질과 대응 태세를 그대로 갈지, 고칠지 정하는 것이다.

기존 시험 65개에 새 시험 20개를 더해 85개가 통과했다. 규칙이 바뀐 시험 3개는 새 규칙에 맞게 고쳤다. AI끼리 시드 24개로 50턴씩 진행해 이전과 비교했다. 조조가 가장 앞선 판은 20판에서 18판으로 줄었고, 거점을 빼앗는 횟수는 약 24% 늘었다.

Files:
- `docs/RULES.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)
- `src/data/dispositions.json` (added)
- `src/data/officers.json` (modified)
- `src/data/index.ts` (modified)
- `src/core/disposition.ts` (added)
- `src/core/stance.ts` (added)
- `src/core/types.ts` (modified)
- `src/core/index.ts` (modified)
- `src/core/combat.ts` (modified)
- `src/core/orders.ts` (modified)
- `src/core/domestic.ts` (modified)
- `src/core/engine.ts` (modified)
- `src/core/ai.ts` (modified)
- `src/App.tsx` (modified)
- `src/ui/styles.css` (modified)
- `src/ui/components/AttackPreviewLines.tsx` (added)
- `src/ui/components/UnitPanel.tsx` (modified)
- `src/ui/components/MarchModal.tsx` (modified)
- `src/ui/canvas/InkMapCanvas.tsx` (modified)
- `src/ui/canvas/InkMap3DCanvas.tsx` (modified)
- `tests/core/disposition.test.ts` (added)
- `tests/core/combat.test.ts` (modified)
- `tests/core/orders.test.ts` (modified)
- `tests/core/hardening.test.ts` (modified)

## Phase 18-1 — 장수 48명 초상화 완성 (완료)

Refs: RQ-16, DC-17, M-16

진입 조건은 이미지 생성 도구를 쓸 수 있는 것이다. 임시 흉상으로 보이던 36명의 얼굴을 채운다.

- [x] 기존 12장과 같은 화풍(한지 바탕, 먹선, 옅은 채색, 가슴 위 구도)으로 36명의 초상화를 만든다. 프롬프트에 기존 게임, 영화, 실존 인물을 본뜨지 말라고 적는다.
- [x] 384×384로 줄여 넣고 `src/data/officers.json`에 연결한다.
- [x] 모든 장수에게 초상화 파일이 있는지 자동 시험으로 확인한다.

종료 조건은 48명 모두 깨지지 않은 초상화로 보이는 것이다.

생성 도구는 Google Gemini이며, 새 그림에는 오른쪽 아래에 도구가 넣은 작은 표시가 있다. Steam에 낼 때 AI 생성 그림을 썼다고 밝혀야 하는지 확인한다.

Files:
- `docs/IMPLEMENT.md` (modified)
- `docs/DESIGN.md` (modified)
- `docs/RULES.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `handsoff.md` (modified)
- `src/data/officers.json` (modified)
- `tests/core/hardening.test.ts` (modified)
- `public/assets/portraits/cao_hong.jpg` (added)
- `public/assets/portraits/cao_ren.jpg` (added)
- `public/assets/portraits/cao_xing.jpg` (added)
- `public/assets/portraits/chen_deng.jpg` (added)
- `public/assets/portraits/chen_gui.jpg` (added)
- `public/assets/portraits/chen_ji.jpg` (added)
- `public/assets/portraits/chen_lan.jpg` (added)
- `public/assets/portraits/cheng_yu.jpg` (added)
- `public/assets/portraits/dian_wei.jpg` (added)
- `public/assets/portraits/gao_shun.jpg` (added)
- `public/assets/portraits/guan_ping.jpg` (added)
- `public/assets/portraits/han_yun.jpg` (added)
- `public/assets/portraits/hao_meng.jpg` (added)
- `public/assets/portraits/hou_cheng.jpg` (added)
- `public/assets/portraits/ji_ling.jpg` (added)
- `public/assets/portraits/jian_yong.jpg` (added)
- `public/assets/portraits/lei_bo.jpg` (added)
- `public/assets/portraits/li_dian.jpg` (added)
- `public/assets/portraits/li_feng.jpg` (added)
- `public/assets/portraits/liu_pi.jpg` (added)
- `public/assets/portraits/liu_xun.jpg` (added)
- `public/assets/portraits/mi_zhu.jpg` (added)
- `public/assets/portraits/qiao_rui.jpg` (added)
- `public/assets/portraits/song_xian.jpg` (added)
- `public/assets/portraits/sun_qian.jpg` (added)
- `public/assets/portraits/wei_xu.jpg` (added)
- `public/assets/portraits/xiahou_yuan.jpg` (added)
- `public/assets/portraits/xu_chu.jpg` (added)
- `public/assets/portraits/xun_you.jpg` (added)
- `public/assets/portraits/yan_xiang.jpg` (added)
- `public/assets/portraits/yang_hong.jpg` (added)
- `public/assets/portraits/yu_jin.jpg` (added)
- `public/assets/portraits/yue_jin.jpg` (added)
- `public/assets/portraits/zang_ba.jpg` (added)
- `public/assets/portraits/zhang_xun.jpg` (added)
- `public/assets/portraits/zhou_cang.jpg` (added)

## Phase 19 — Unity 기반: 프로젝트와 규칙 엔진 뼈대 (완료)

Refs: RQ-21, RQ-22, DC-23, DC-24, M-21

진입 조건은 사용자의 M4 Mac에 Unity 6이 설치된 것이다. 웹판 동결 결정에 따라 모든 새 작업을 이곳에서 시작한다.

- [x] `unity/`에 Unity 6 URP 프로젝트를 만든다. 버전은 Mac과 Windows 빌드를 모두 지원하는 6000.3.31f1로 고정한다.
- [x] `UnityEngine`을 참조하지 않는 규칙 엔진 패키지와, Unity 없이 도는 시험을 만든다.
- [x] 난수와 헥스 계산, 이동과 지배 영역, 길 찾기를 시험과 함께 옮긴다. 웹판과 결과가 같은지 비교한다.
- [x] 장수, 기질, 특기, 중원 지도 데이터를 옮기고 C#에서 읽는다.
- [x] Unity에서 패키지가 오류 없이 컴파일되는지 확인한다.

종료 조건은 명령줄 시험이 통과하고 Unity가 같은 코드를 컴파일하는 것이다.

시험 13개가 명령줄(`core-tests/run.sh`, 약 2초)과 Unity 6000.3.31f1의 EditMode 시험에서 모두 통과했다. 웹판에서 뽑은 답안(난수 다섯 시드, 이동 범위와 길 찾기 60가지, 남은 이동 비용 30가지)과 결과가 같다. 이동 비용과 지배 영역 값을 일부러 틀리게 바꾸면 시험이 실패하는 것도 확인했다. 웹판을 지운 뒤에도 비교할 수 있게 답안은 `core-tests/golden/`에 남긴다.

Unity 시험은 편집기를 닫은 상태에서 다음처럼 돌린다.

```sh
/Applications/Unity/Hub/Editor/6000.3.31f1/Unity.app/Contents/MacOS/Unity -batchmode \
  -projectPath "$PWD/unity" -runTests -testPlatform EditMode -testResults /tmp/unity-tests.xml -logFile -
```

Files:
- `.gitignore` (modified)
- `README.md` (modified)
- `handsoff.md` (modified)
- `docs/RULES.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `unity/ProjectSettings/ProjectVersion.txt` (added)
- `unity/ProjectSettings/ProjectSettings.asset` (added)
- `core-tests/NuGet.config` (added)
- `core-tests/Sam11.CoreTests.csproj` (added)
- `core-tests/TestRunner.cs` (added)
- `core-tests/golden/web-v0.5-movement.json` (added)
- `core-tests/run.sh` (added)
- `unity/Assets/StreamingAssets/Data/dispositions.json` (added)
- `unity/Assets/StreamingAssets/Data/officers.json` (added)
- `unity/Assets/StreamingAssets/Data/scenario-zhongyuan.json` (added)
- `unity/Assets/StreamingAssets/Data/traits.json` (added)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Hex.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/HexMap.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Json.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Movement.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Rng.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Sam11.Core.asmdef` (added)
- `unity/Packages/com.sam11.core/Tests/GameDataTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/HexTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/MovementTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/RngTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/Sam11.Core.Tests.asmdef` (added)
- `unity/Packages/com.sam11.core/Tests/TestFiles.cs` (added)
- `unity/Packages/com.sam11.core/package.json` (added)
- `unity/Packages/manifest.json` (added)
- `unity/Packages/packages-lock.json` (added)

## Phase 20 — Unity 첫 전투판: 규칙과 화면을 함께 (진행 중)

Refs: RQ-20, RQ-21, RQ-22, RQ-24, RQ-25, RQ-27, RQ-29, RQ-30, RQ-31, RQ-32, RQ-33, RQ-34, RQ-35, RQ-36, RQ-37, RQ-38, RQ-39, DC-21, DC-22, DC-23, DC-24, DC-25, DC-27, DC-28, DC-30, DC-32, DC-33, DC-34, DC-35, DC-36, DC-37, DC-38, DC-39, DC-40, DC-41, DC-42, DC-43, DC-44, DC-45, DC-46, DC-47, DC-48, DC-49, DC-50, DC-51, M-21, M-22, M-24, M-25, M-27, M-29, M-30, M-31, M-32, M-33, M-34, M-35, M-36, M-37, M-38, M-39, M-40, M-41, M-42, M-43, M-44, M-45, M-46

진입 조건은 Phase 19 완료다. 엔진을 다 만든 뒤 화면을 붙이지 않고, 작은 전투 하나를 규칙과 화면까지 함께 만들어 일찍 해 본다.

- [x] Phase 20-1: 성 하나, 산과 강이 있는 지형, 작은 병사 대열이 맞붙는 장면과 팬·줌·회전 카메라, 헥스 선택을 만든다. 병사 수를 늘려 가며 M4에서 초당 프레임 수를 잰다. 조조군이 여포의 복양성을 치는 작은 전장을 쓴다.
- [x] Phase 20-2: 턴 조작, 이동, 일반 공격, 공성, 혼란 계략, 기질에 따른 자동 진행, 대응 태세를 엔진에 옮기고 화면에서 조작한다. 상대 세력은 AI가 움직인다.
- [x] Phase 20-2: 실제 상태와 세력이 아는 정보를 나누고, AI와 미리보기가 실제 상태를 읽지 못하게 막는다.
- [x] Phase 20-3: 사용자가 해 보고 준 의견을 고친다. 창 크기, 지도 끌기와 확대, 부대의 공격력과 방어력, 다가가서 공격(RL-115, RL-116, RL-216, DC-36).
- [x] Phase 20-4: 명중률을 넣고, 공격받을 때마다 확률을 보고 대응을 고르게 한다. 정신력을 써서 집중한다(RL-209~214, RL-217~219, DC-37, DC-38).
- [x] Phase 20-5: 병과 기본 전법 다섯과 장수 전법 넷, 쉬기를 데이터 파일 기반으로 넣고 맡긴 부대와 AI도 쓰게 한다. 대응을 고르는 세 방식(내가 선택, 장수가 알아서, 자동 선택)을 넣는다. 굳게 지키기는 맞을 확률 대신 피해 감소율로 바꾸고, 왼쪽에 부대와 거점 목록을 둔다. 혼란·묶임·틈·집중은 움직이는 표식으로 보여 준다(RL-203~205, RL-220~225, RQ-32, RQ-33, DC-39~DC-41).
- [x] Phase 20-6: 대응 방식에서 자동 선택을 뺀다. 전장에서 축소하면 이어지는 전국 지도를 만들어, 나라마다 지배하는 땅을 색으로 보여 준다(RL-224, RL-802~805, RQ-34, DC-40, DC-42).
- [x] Phase 20-7: 도시마다 다른 성을 만든다. 지역 양식 여섯과 이름난 도시의 건물, 성 밖의 밭·마을·나루를 블렌더 코드로 만들고, 전국 지도에서 성을 크게 보여 준다(RQ-35, DC-43).
- [x] Phase 20-8: 전국 지도에서 내 도시의 땅에 시설을 짓는다. 땅의 종류, 시설의 이어짐, 수입과 병량, 병사와 무기, 치안을 엔진에 만들고, 시설 모델과 명령 화면을 붙인다(RL-501~516, RQ-36, DC-44).
- [x] Phase 20-9: 일을 맡을 장수를 도시 상황에 맞게 자동으로 고른다. 사용자가 시설과 일을 정하면 사람 수와 장수를 골라 까닭과 함께 보여 주고, 직접 바꿀 수 있게 한다(RL-517, RQ-36).
- [x] Phase 20-10: 전국 지도의 정보창을 왼쪽으로 옮기고, 끌어서 옮기기와 접기를 넣는다. 오른쪽 위의 기록을 한 줄로 접을 수 있게 한다(RQ-37, DC-45).
- [x] Phase 20-11: 시장과 농장을 그 자리에서 키운다. 들판에 짓는 시장의 짝으로 역참을 더하고, 맡긴 일을 취소하거나 장수만 빼는 단추를 넣는다(RL-505, RL-513, RL-518, RL-519).
- [x] Phase 20-12: 전국 지도에 도시 네 곳(신야, 상용, 안정, 운남), 관문, 항구를 놓고, 그곳으로만 산과 큰 강을 지나는 길을 계산해 그린다(RQ-38, DC-46, RL-806~809).
- [x] Phase 20-13: 성이 차례마다 사거리 안의 적 하나를 쏜다(RL-403). 쏠 부대와 피해를 차례를 마치기 전에 보여 주고, 성의 사거리를 칸에 표시한다(RQ-38).
- [x] Phase 20-14: 관문을 두고 싸우는 전장을 만들어, 좁은 길목에서 적은 병력으로 버티는 싸움을 해 본다(RQ-38, RL-117, RL-118, RL-407~410, DC-48).
- [x] Phase 20-15: 이름표와 목록의 초상화를 얼굴 위주로 잘라 또렷하게 보이고, 다가갈수록 크게 한다(RQ-22).
- [x] Phase 20-16: 수묵 화풍을 켜고 끌 수 있는 화면 효과로 시험한다. 붓 윤곽선, 먹의 농담, 종이 결을 넣고 속도를 잰다(RQ-39, DC-49).
- [x] Phase 20-17: 항구에서 배를 타고 모래톱에 내리는 싸움을 만든다. 배에서 강가의 성벽을 치되 점령은 뭍에서 한다. 연진을 지키거나 치는 전장을 만든다(RQ-38, RL-411~415, DC-50).
- [x] Phase 20-18: 강둑에 화살탑을 짓고 모래톱 앞 물목을 쇠사슬로 막는다. 상대는 부수거나 돌아가고, AI도 짓고 부순다(RQ-38, RL-416~419, DC-51).
- [ ] 지형이 만드는 전법, 계략, 불을 데이터 파일 기반으로 구현한다.
- [ ] 병과 숙련과 진화(규칙서 15장)를 기병과 노병에서 시험한다. 노병의 단계별 효과는 만들기 전에 규칙서에 먼저 적는다.
- [ ] 둑, 언 강, 진창, 불탄 숲을 칸의 상태로 구현한다.
- [ ] 같은 시드와 명령의 결과가 같은지, 저장과 복원이 같은지 시험한다.
- [x] 장수 초상화 48장을 Unity로 옮긴다.
- [ ] 사용자가 전투를 해 본 뒤 웹판 코드와 웹판용 도구 설정을 저장소에서 지운다.

규칙서 1~3장의 "대조 필요" 항목은 그 규칙을 구현하기 전에 대조한다.

종료 조건은 사용자가 M4 Mac에서 전투를 해 보고 화질과 병사 크기, 기질과 대응 태세, 병과 진화를 그대로 갈지 정하는 것이다. 속임수 중 장수를 보내야 하는 것은 Phase 21에서 마친다.

### Phase 20-1 결과 (2027-01-01)

복양성 앞 들판에서 부대 11개, 병사 800명이 맞붙는 장면을 만들었다. 모델, 무늬, 셰이더, 병사 동작은 모두 직접 만들었다. 아직 명령은 내릴 수 없고, 부대를 고르면 이동 범위와 칠 수 있는 적이 보인다.

M4 Mac에서 앱으로 빌드해 2940×1790 화면, 수직 동기화를 끈 상태로 잰 초당 프레임 수(평균)다.

| 병사 수 | 전장 전체 | 기본 시점 | 부대 바로 옆 |
|---|---|---|---|
| 800명 (지금 크기) | 81 | 82 | 61 |
| 2,394명 | 72 | 72 | 55 |
| 4,787명 | 66 | 64 | 48 |

- 병사를 6배로 늘려도 20% 남짓만 느려진다. 부담은 병사보다 화면 해상도와 풀, 나무에서 온다. 더 빨라야 하면 렌더 배율부터 낮춘다.
- 가까운 시점의 가장 느린 1%는 51 FPS라서 60 아래로 떨어지는 순간이 있다.
- 고르기, 끌기, 휠, 오른쪽 끌기, W와 Q 키는 가짜 입력을 넣어 작동을 확인했다. 실제 마우스와 트랙패드의 느낌은 사용자가 확인한다.
- 모델이 180도 돌아간 채 들어와 기병이 적에게 등을 보이던 오류를 고쳤다. 같은 일이 생기면 `ModelTests`가 잡는다. 고치기 전 모델에서는 이 시험 21개가 모두 실패했다.
- 명령줄 시험 14개, Unity 시험 35개가 통과했다.

앱 빌드와 화면 찍기는 다음처럼 한다. `-do`에 할 일을 `;`로 나눠 적으면 마우스와 글쇠 입력을 흉내 내고, `shot 이름`마다 화면을 저장한다. `look`은 `열,행,회전,거리`다. 할 수 있는 일은 `DevCapture.cs`에 있다.

```sh
/Applications/Unity/Hub/Editor/6000.3.31f1/Unity.app/Contents/MacOS/Unity -batchmode -quit \
  -projectPath "$PWD/unity" -buildTarget StandaloneOSX -executeMethod Sam11.Editor.Build.Mac -logFile -
unity/Build/sam11.app/Contents/MacOS/sam11 -size 1920x1080 -seed 3 -shot /tmp/shot.png \
  -do "look 10,8,-14,122; unit xiahou_dun; shot range; cell 11,7; idle; unit zhang_liao; press 공격; idle; shot after"
```

Files:
- `.gitignore` (modified)
- `README.md` (modified)
- `handsoff.md` (modified)
- `docs/RULES.md` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `unity/Assets/Settings/DefaultVolumeProfile.asset` (modified)
- `unity/Assets/Settings/PC_RPAsset.asset` (modified)
- `unity/Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/GameDataTests.cs` (modified)
- `unity/ProjectSettings/EditorBuildSettings.asset` (modified)
- `unity/ProjectSettings/ProjectSettings.asset` (modified)
- `unity/Assets/Scenes/SampleScene.unity` (deleted)
- `art/build.py` (added)
- `art/build.sh` (added)
- `art/castle.py` (added)
- `art/mesh.py` (added)
- `art/nature.py` (added)
- `art/soldier.py` (added)
- `art/textures.py` (added)
- `unity/Assets/Art/Resources/Banners/lu.png` (added)
- `unity/Assets/Art/Resources/Banners/shu.png` (added)
- `unity/Assets/Art/Resources/Banners/wei.png` (added)
- `unity/Assets/Art/Resources/Banners/yuan.png` (added)
- `unity/Assets/Art/Resources/Models/banner.fbx` (added)
- `unity/Assets/Art/Resources/Models/bow_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/bow_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/bow_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/broad0_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/broad0_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/broad0_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/broad1_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/broad1_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/broad1_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/broad2_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/broad2_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/broad2_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/castle.fbx` (added)
- `unity/Assets/Art/Resources/Models/cavalry_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/cavalry_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/cavalry_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/grass0.fbx` (added)
- `unity/Assets/Art/Resources/Models/grass1.fbx` (added)
- `unity/Assets/Art/Resources/Models/grass2.fbx` (added)
- `unity/Assets/Art/Resources/Models/halberd_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/halberd_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/halberd_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/palisade.fbx` (added)
- `unity/Assets/Art/Resources/Models/pine0_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/pine0_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/pine0_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/pine1_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/pine1_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/pine1_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/pine2_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/pine2_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/pine2_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/rock0.fbx` (added)
- `unity/Assets/Art/Resources/Models/rock1.fbx` (added)
- `unity/Assets/Art/Resources/Models/rock2.fbx` (added)
- `unity/Assets/Art/Resources/Models/spear_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/spear_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/spear_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/sword_0.fbx` (added)
- `unity/Assets/Art/Resources/Models/sword_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/sword_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/tent.fbx` (added)
- `unity/Assets/Art/Resources/Portraits/cao_cao.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/cao_hong.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/cao_ren.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/cao_xing.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/chen_deng.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/chen_gong.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/chen_gui.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/chen_ji.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/chen_lan.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/cheng_yu.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/dian_wei.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/gao_shun.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/guan_ping.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/guan_yu.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/guo_jia.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/han_yun.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/hao_meng.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/hou_cheng.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/ji_ling.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/jian_yong.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/lei_bo.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/li_dian.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/li_feng.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/liu_bei.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/liu_pi.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/liu_xun.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/lu_bu.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/mi_zhu.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/qiao_rui.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/song_xian.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/sun_qian.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/wei_xu.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/xiahou_dun.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/xiahou_yuan.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/xu_chu.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/xun_you.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/xun_yu.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/yan_xiang.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/yang_hong.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/yu_jin.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/yuan_shu.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/yue_jin.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/zang_ba.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/zhang_fei.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/zhang_liao.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/zhang_xun.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/zhao_yun.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/zhou_cang.jpg` (added)
- `unity/Assets/Art/Resources/Shaders/Banner.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Building.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Common.hlsl` (added)
- `unity/Assets/Art/Resources/Shaders/Foliage.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Grass.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Ground.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Passes.hlsl` (added)
- `unity/Assets/Art/Resources/Shaders/Sky.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Soldier.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Water.shader` (added)
- `unity/Assets/Art/Resources/Textures/bumps.png` (added)
- `unity/Assets/Art/Resources/Textures/leaves.png` (added)
- `unity/Assets/Art/Resources/Textures/noise.png` (added)
- `unity/Assets/Art/Resources/rig.json` (added)
- `unity/Assets/Scenes/Battlefield.unity` (added)
- `unity/Assets/Scripts/Editor/Build.cs` (added)
- `unity/Assets/Scripts/Editor/ModelImport.cs` (added)
- `unity/Assets/Scripts/Editor/Sam11.Editor.asmdef` (added)
- `unity/Assets/Scripts/Tests/ModelTests.cs` (added)
- `unity/Assets/Scripts/Tests/Sam11.View.Tests.asmdef` (added)
- `unity/Assets/Scripts/View/Art.cs` (added)
- `unity/Assets/Scripts/View/Battlefield.cs` (added)
- `unity/Assets/Scripts/View/CameraRig.cs` (added)
- `unity/Assets/Scripts/View/DevCapture.cs` (added)
- `unity/Assets/Scripts/View/Field.cs` (added)
- `unity/Assets/Scripts/View/Ground.cs` (added)
- `unity/Assets/Scripts/View/HexPaint.cs` (added)
- `unity/Assets/Scripts/View/Hud.cs` (added)
- `unity/Assets/Scripts/View/Mood.cs` (added)
- `unity/Assets/Scripts/View/Sam11.View.asmdef` (added)
- `unity/Assets/Scripts/View/Scatter.cs` (added)
- `unity/Assets/Scripts/View/SoldierMotion.cs` (added)
- `unity/Assets/Scripts/View/Troops.cs` (added)
- `unity/Assets/Settings/Panel.asset` (added)
- `unity/Assets/Settings/Theme.tss` (added)
- `unity/Assets/StreamingAssets/Data/battle-puyang.json` (added)
- `unity/ProjectSettings/SceneTemplateSettings.json` (added)

### Phase 20-2 결과 (2027-01-02)

복양 공방을 처음부터 승패까지 할 수 있다. 조조군 여섯 부대를 직접 움직이고 여포군은 AI가 움직인다. 15턴 안에 복양을 차지하면 이기고, 기한을 넘기거나 부대를 모두 잃으면 진다.

**옮긴 규칙**: 이동과 지배 영역, 이동 취소, 일반 공격, 공성, 혼란 계략, 입성, 병량, 목표와 [진행], 기질에 따른 판단과 기력 변화, 대응 태세 세 가지, AI의 속임수(규칙서 RL-101~114, RL-201, RL-207, RL-209~215, RL-402, RL-406, RL-901~904, RL-906, RL-907). 안개, 포로, 성이 먼저 쏘는 사격(RL-403)은 아직 없다.

**조작**

| 할 일 | 방법 |
|---|---|
| 부대 고르기 | 부대나 이름표를 누른다. Tab은 아직 명령하지 않은 다음 부대 |
| 이동 | 파란 칸을 누른다. 행동하기 전에는 [이동 취소] |
| 공격, 혼란 계략, 공성 | 적이나 성을 누르고 결과를 본 뒤 단추를 누른다 |
| 태세와 목표 | 왼쪽 카드에서 태세를 고른다. 멀리 있는 적, 성, 칸을 누르면 [목표로 정하기]가 나온다 |
| 턴 넘기기 | [진행]이나 Enter. 맡긴 부대가 할 일과 이유가 그 위에 미리 나온다 |
| 빨리 넘기기 | 재생 중에 [빨리 넘기기]나 Space |
| 시점 | 끌기·WASD 이동, 휠 확대, 오른쪽 끌기·Q E 회전 |

**확인한 것**

- 명령줄 시험 40개, Unity 시험 61개가 통과했다. 웹판에서 뽑은 전투 답안 240건과 결과가 같다.
- AI끼리 300판을 싸우면 조조군이 52%를 이긴다. 가운데 값은 13턴이고, 열 판 중 여덟 판이 8~15턴에 끝난다. 처음 배치에서는 조조군이 늘 이겨서 여포군의 병력과 성벽을 올렸다. 사람이 할 때의 난이도는 아니다.
- M4 Mac 앱에서 가짜 마우스와 글쇠 입력으로 선택, 이동과 취소, 공격, 사격, 혼란, 공성, 함락, 목표와 [진행], AI 차례, 전멸 패배, 승리, 다시 싸우기를 확인했다. 성 함락은 성벽을 낮추고 부대를 성 옆에 둔 임시 데이터로 보았다. 기한을 넘긴 패배는 엔진 시험으로만 확인했다.
- 병사 887명, 2940×1790, 수직 동기화를 끈 상태에서 기본 시점 66 FPS, 가까운 시점 63 FPS, 싸우는 중 61 FPS(느린 1%는 49 FPS)다.
- 다시 싸우기를 누르면 땅 무늬, 나뭇잎, 깃발 글자가 사라지던 오류를 고쳤다. 엔진은 셰이더 전역 값이나 셰이더에 선언하지 않은 재질 값에 든 그림을 쓰지 않는 것으로 보고 지운다. 그런 그림은 쓰는 객체가 필드로 붙잡는다.

**확인하지 못한 것**: 실제 마우스와 트랙패드의 느낌, 재생 속도와 글씨 크기가 편한지, 난이도와 재미. Windows에서는 실행하지 않았다. Mac 화면이 꺼진 동안 켠 앱이 한 번 멈췄다. 화면을 켠 채로는 같은 일이 없었지만 원인은 확정하지 못했다.

균형을 다시 잴 때는 `core-tests/run.sh balance 300`을 쓴다.

Files:
- `README.md` (modified)
- `core-tests/TestRunner.cs` (modified)
- `core-tests/run.sh` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Shaders/Ground.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Soldier.shader` (modified)
- `unity/Assets/Scenes/Battlefield.unity` (modified)
- `unity/Assets/Scripts/View/Art.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Ground.cs` (modified)
- `unity/Assets/Scripts/View/HexPaint.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/SoldierMotion.cs` (modified)
- `unity/Assets/Scripts/View/Troops.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-puyang.json` (modified)
- `unity/Assets/StreamingAssets/Data/traits.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Movement.cs` (modified)
- `core-tests/Balance.cs` (added)
- `core-tests/golden/web-v0.5-combat.json` (added)
- `unity/Assets/Art/Resources/Shaders/Arrow.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Arrow.shader.meta` (added)
- `unity/Assets/Scripts/View/Arrows.cs` (added)
- `unity/Assets/Scripts/View/Arrows.cs.meta` (added)
- `unity/Assets/Scripts/View/CommandDesk.cs` (added)
- `unity/Assets/Scripts/View/CommandDesk.cs.meta` (added)
- `unity/Assets/Scripts/View/Director.cs` (added)
- `unity/Assets/Scripts/View/Director.cs.meta` (added)
- `unity/Assets/Scripts/View/Words.cs` (added)
- `unity/Assets/Scripts/View/Words.cs.meta` (added)
- `unity/Assets/StreamingAssets/Data/rules.json` (added)
- `unity/Assets/StreamingAssets/Data/rules.json.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/AssemblyInfo.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/AssemblyInfo.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Events.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Events.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Korean.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Korean.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Orders.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Orders.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/TraitRules.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/TraitRules.cs.meta` (added)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs.meta` (added)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs.meta` (added)
- `unity/Packages/com.sam11.core/Tests/TestBattle.cs` (added)
- `unity/Packages/com.sam11.core/Tests/TestBattle.cs.meta` (added)

### Phase 20-3 결과 (2027-01-02)

사용자가 Phase 20-2를 해 보고 준 의견을 고쳤다.

| 의견 | 고친 것 |
|---|---|
| 창이 너무 작다 | 시험 때 쓴 작은 크기가 저장돼 그대로 열렸다. 이제 늘 화면 높이의 80%로 가운데에 열린다. 1470×956 화면에서 1182×767로 확인 |
| 끌어도 지도가 덜 따라온다 | 잡은 땅이 마우스 끝에 그대로 붙는다. 앱에서 여섯 방향으로 끌어 잰 차이가 0.0픽셀 |
| 확대와 축소가 안 된다 | 휠, 두 손가락 밀기, 벌리기, `+`·`-` 글쇠, 위쪽 단추로 된다. macOS 휠·벌리기 이벤트를 앱 안에 흘려 넣어 확인. 가리킨 곳은 제자리에 있다 |
| 대표 장수와 부대의 능력이 안 보인다 | 카드에 공격력, 방어력, 주장과 부장의 능력이 나온다. 부장이 올려 준 능력에는 그 이름이 붙는다. 복양 전장의 다섯 부대에 부장을 태웠다 |
| 붙어 있어야만 공격되는 것이 어색하다 | 이번 턴에 닿는 적이면 [다가가서 공격] 한 번으로 옮겨 가서 친다. 설 칸은 초록으로 미리 보인다 |
| "목표로 정하기"가 어색하다 | "이번 턴에 바로"와 "여러 턴 맡기기"로 나누고 [계속 추격하기], [성으로 진격하기], [이곳까지 행군하기]로 바꿨다 |

- 명령줄 시험 43개, Unity 시험 64개가 통과했다. 부장을 태운 뒤에도 AI끼리 400판의 승률은 52:48이다.
- 확대와 끌기의 실제 손 느낌, Windows의 휠은 미검증이다.
- 회피와 반격 확률, 공격받을 때 고르는 방법은 사용자 결정을 기다린다(DC-37).
- 켜 둔 앱을 덮어쓰지 않고 시험하려면 빌드 명령에 `-out 경로`를 붙인다.

Files:
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Scenes/Battlefield.unity` (modified)
- `unity/Assets/Scripts/Editor/Build.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-puyang.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)
- `unity/ProjectSettings/ProjectSettings.asset` (modified)
- `unity/Assets/Plugins.meta` (added)
- `unity/Assets/Plugins/macOS.meta` (added)
- `unity/Assets/Plugins/macOS/Sam11Zoom.dylib` (added)
- `unity/Assets/Plugins/macOS/Sam11Zoom.dylib.meta` (added)
- `unity/Assets/Scripts/View/WindowStart.cs` (added)
- `unity/Assets/Scripts/View/WindowStart.cs.meta` (added)
- `unity/Assets/Scripts/View/ZoomInput.cs` (added)
- `unity/Assets/Scripts/View/ZoomInput.cs.meta` (added)
- `unity/Native/build.sh` (added)
- `unity/Native/zoom.m` (added)

### Phase 20-4 결과 (2027-01-02)

공격받을 때마다 확률을 보고 고르는 방식으로 바꿨다. 미리 정해 두는 태세는 없앴다.

| 하는 일 | 조작 |
|---|---|
| 공격 결과 미리 보기 | 내 부대를 고르고 적을 누르면 적의 대응마다 가능성, 명중, 피해, 받을 반격이 표로 나온다. 기질을 모르면 가능성은 "?"다 |
| 공격받았을 때 | 전투가 멈추고 세 대응이 나온다. 1·2·3이나 누르기로 고르고, Enter는 장수의 뜻대로, [이번 턴은 알아서]는 그 턴의 남은 공격까지 장수에게 맡긴다 |
| 집중 | 내 부대 카드의 [집중]. 정신력 50을 쓰고 다음 내 차례까지 내 명중 +30%, 적의 명중 −30% |

- **대응의 성격**: 맞받아치기는 반격이 세고, 굳게 지키기는 피해가 3분의 2쯤이며, 흘려 물러나기는 맞을 확률이 절반이지만 맞으면 1.5배로 다친다.
- **균형**: 한 가지를 고집하면 늘 유리해지지 않게 수치를 맞췄다. `core-tests/run.sh balance 300`에서 AI끼리는 50:50이다. 조조군이 집중을 쓰며 한 대응만 고집하면 승률은 맞받아치기 71%, 지키기 72%, 물러나기 71%다. 집중을 안 쓰면 15%다. 사람이 해 본 값이 아니라 정해진 방식으로 굴린 값이다.
- **사용자 의견 반영**: 흘려 물러나기를 한 턴에 한 번만 쓰던 제한을 없앴다. 물러날 칸이 없을 때만 못 쓴다(RL-212). 대응마다 얻는 것과 약점을 한 줄로 적었다.
- 명중률이 들어가자 조조군이 89% 이겼다. 복양성을 성벽 6,000, 수비병 10,000으로 올려 맞췄다.
- 집중에는 처음에 기력을 썼다가 정신력으로 나눴다. 이유는 DC-38에 있다.
- 공격 공식은 웹판과 계속 견준다. 대응의 배율만 웹판 값으로 되돌려 놓고 비교한다.
- **확인**: 명령줄 시험 52개와 Unity 시험 73개 통과. M4 앱에서 물음, 고를 수 없는 대응의 이유, 빗나감과 반격 빗나감, 집중 표시를 화면으로 보고, 가짜 입력으로 10턴째 승패가 날 때까지 오류 없이 돌렸다.
- **미검증**: 멈추는 횟수가 거슬리는지와 재미는 사용자 확인 대기. Windows.

Files:
- `core-tests/Balance.cs` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Scenes/Battlefield.unity` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-puyang.json` (modified)
- `unity/Assets/StreamingAssets/Data/dispositions.json` (modified)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Events.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/TestBattle.cs` (modified)

### Phase 20-5 결과 (2027-01-02)

전법과 쉬기를 넣고, 만드는 동안 사용자가 준 의견(대응을 고르는 세 방식, 굳게 지키기의 피해 감소율, 왼쪽 목록)을 함께 반영했다.

| 하는 일 | 조작 |
|---|---|
| 전법 | 내 부대를 고르고 적을 누른 뒤 [공격 방법]에서 전법을 고르면 결과 표가 바뀐다. 기력이 모자라면 이유가 나온다 |
| 쉬기 | 움직이지 않고 [진행]하거나 [쉬기]. 기력 +15, 적과 붙어 있으면 +5 |
| 대응을 고르는 방식 | 오른쪽 아래의 [내가 선택], [장수가 알아서], [자동 선택]. 고른 값은 다음 판에도 남는다 |
| 왼쪽 목록 | [부대]와 [거점]. 누르면 그리로 간다. 행동을 마친 부대는 흐리게 보인다 |

- **전법**: 병과마다 하나, 여포·장료·하후돈·허저에게 장수 전법 하나씩. 모두 `tactics.json`의 효과 조합이다(DC-39). 미뤄 둔 특기 용돌, 필중, 파진도 함께 작동한다.
- **굳게 지키기**: 반드시 맞는 대신 피해가 25% 줄어든다. 집중하면 20%p, 철벽은 10%p, 불굴은 15%p 더 줄어든다. 장수의 능력은 방어력에 이미 들어 있어 여기에 다시 넣지 않았다. 방어만 올리는 명령을 따로 두지 않고 집중 하나로 둔다.
- **상태 표식**: 혼란은 머리 위를 도는 별과 두리번거리는 병사, 묶임은 발밑의 쇠사슬, 틈은 붉은 화살표, 집중은 피어오르는 푸른 빛이다. 거짓 명령 계략의 표식은 그 계략을 넣을 때 더한다.
- **적을 고를 때의 화면**: 내 카드를 줄이고, 두 부대가 카드에 가리면 시점을 옆으로 옮긴다.
- **균형**: `core-tests/run.sh balance 300`. 조조군이 집중을 쓰며 한 대응만 고집하면 맞받아치기 63%, 지키기 70%, 물러나기 60%다. 장수가 알아서는 58%, 자동 선택은 90%, 집중을 안 쓰면 54%다. 공격의 40%쯤이 전법이다. 내가 선택이면 한 턴에 두세 번 묻는다.
- 전법이 들어가자 굳게 지키기만 해도 96% 이겼다. 밀려나지 않아 성 앞 자리를 지키는 이득이 컸다. 굳게 지키기의 반격을 줄이고 맞받아치기의 반격을 늘려 맞췄다. 복양성은 성벽 7,500, 수비병 12,000으로 올렸다.
- **AI끼리는 조조군 36%다.** 사람이 집중과 대응을 고르면 유리해지므로 일부러 그대로 두었다.
- **확인**: 명령줄 시험 63개, Unity 시험 84개 통과. M4 앱을 가짜 입력으로 움직여 전법의 결과 표와 연출(묶임, 틈), 장수 전법의 안내와 결과 표, 쉬기, 흐려진 목록, 거점 목록, 상태 표식 넷을 눈으로 보았고, 세 방식으로 한 판씩 승패까지 예외 없이 마쳤다. 장수 전법이 맞는 연출과 밀려나는 연출은 눈으로 보지 못했고 명령줄 시험으로만 확인했다.
- **미검증**: 전법의 재미와 세기, 세 방식 가운데 무엇이 편한지는 사용자 확인 대기. Windows.

Files:
- `core-tests/Balance.cs` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Shaders/Mark.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Mark.shader.meta` (added)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/Marks.cs` (added)
- `unity/Assets/Scripts/View/Marks.cs.meta` (added)
- `unity/Assets/Scripts/View/Troops.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-puyang.json` (modified)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Assets/StreamingAssets/Data/tactics.json` (added)
- `unity/Assets/StreamingAssets/Data/tactics.json.meta` (added)
- `unity/Assets/StreamingAssets/Data/traits.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Events.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Orders.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/TraitRules.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs` (modified)

### Phase 20-6 결과 (2027-01-02)

대응 방식에서 자동 선택을 빼고, 전장에서 이어지는 전국 지도를 넣었다. 지도가 너무 둥글다는 사용자 의견을 받아 모양을 고쳤다.

| 하는 일 | 조작 |
|---|---|
| 전국 지도 | 계속 축소하거나 [전국 지도], `M`. 돌아올 때는 [전장으로], `M`, `Esc` |
| 나라 고르기 | 왼쪽 세력 목록, 나라와 도시의 이름, 땅을 누른다. 그 나라만 짙게 남고 도시 수와 땅의 비율이 나온다 |

- **지도 자료**: `world-196.json`에 도시 42곳, 세력 19개, 해안, 강 15개, 산줄기, 호수를 경도와 위도로 적었다. 세력의 영토는 시험용이며 사료와 대조하지 않았다(RL-805).
- **지배 구역**: 땅을 따라 잰 거리로 가장 가까운 도시에 준다. 산과 강은 건너기 어려운 만큼 멀게 친다. 바다와 너무 먼 땅은 주인이 없다.
- **모양**: 가운데에서 둥글게 좁히던 도법이 해안을 공처럼 휘게 했다. 가로와 세로를 따로, 조금만 좁히고 가로를 1.2배 늘렸다. 지도의 범위를 넓혀 가장자리 안개가 화면 안으로 들어오지 않게 하고, 강과 해안은 점을 지나는 부드러운 선으로 이었다.
- **멀리서 볼 때**: 그림자는 미리 계산한 것을 쓰고(`Continent.Shade`), 땅은 거리에 따라 세 가지 자세함으로 바꾸며, 아주 멀면 전장의 자세한 땅도 거친 땅이 대신한다. 무늬는 멀수록 크게 늘려 되풀이되어 보이지 않게 한다.
- **시점**: 멀어지면 북쪽이 위로 선다. 전장 밖에서는 660m보다 가까이 가지 못해 전국 지도에 머문다. 대응을 물으면 그 싸움이 있는 곳으로 돌아온다.
- **이름**: 나라 이름은 땅의 넉넉한 곳에 두고, 끝까지 축소했을 때 다른 이름과 겹치면 성의 위나 아래로 옮긴다.
- **만드는 시간**: 땅의 굴곡 계산을 Burst로 옮겼다. 에디터에서 전장 7.5초 → 1.2초, 대륙 13.5초 → 0.4초. 지배 구역은 1.7초다.
- **시험이 찾아 고친 것**: [전장으로]가 처음 자리가 아닌 전장 가장자리에 도착함, 끝까지 축소해도 남쪽 도시가 화면 밖에 있음, 전장과 대륙의 높이가 최대 17m 어긋남(전장 가장자리에 32m 벽을 내려 가림).
- **화면을 보고 고친 것**: 땅의 점무늬(짧게 되풀이되는 무늬), 중간 거리에서 사라지는 강물(전장과 대륙의 물이 바닥 높이를 함께 씀), 끊기는 좁은 강, 전장 가장자리의 지형이 바깥으로 늘어난 자국, 빈 땅을 확대하면 뜨던 전투 화면.
- **확인**: 명령줄 시험 69개, Unity 시험 98개 통과. M4 앱을 가짜 입력으로 움직여 끝까지 축소하기, 나라 고르기, 다른 성으로 확대하기, [전장으로], 부대 고르기, 축소해 둔 채 공격받으면 그 자리로 돌아오기, 세 턴의 진행을 눈으로 보았다. 새 `AtlasTests`는 시점, 누른 자리의 도시, 이음새, 물에 잠긴 도시, 이름 겹침을 화면 없이 따진다.
- **균형**: 자동 선택을 뺀 뒤 300판에서 조조군 승률은 장수가 알아서 58%, 집중까지 안 쓰면 14%다. 앞 단계의 54%는 자동 선택으로 잰 값이었다.
- **속도** (M4, 1440×900, 다른 앱이 켜진 채): 전장 56 FPS, 끝까지 축소 50 FPS. 처음에는 12 FPS였다.
- **미검증**: 멀리서 지도를 끌기, 한 판을 끝까지 하기, 앱 시작 시간, 색의 짙기와 모양에 대한 사용자 확인. Windows.
- **알려진 점**: 남해와 교지 사이의 반도처럼 도시에서 먼 좁은 땅은 주인이 없다. 지배 구역은 시험용이라 그대로 두었다.

Files:
- `core-tests/Balance.cs` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Shaders/Common.hlsl` (modified)
- `unity/Assets/Art/Resources/Shaders/Ground.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Water.shader` (modified)
- `unity/Assets/Scripts/Tests/AtlasTests.cs` (added)
- `unity/Assets/Scripts/Tests/AtlasTests.cs.meta` (added)
- `unity/Assets/Scripts/View/Atlas.cs` (added)
- `unity/Assets/Scripts/View/Atlas.cs.meta` (added)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/Continent.cs` (added)
- `unity/Assets/Scripts/View/Continent.cs.meta` (added)
- `unity/Assets/Scripts/View/Ground.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/Landform.cs` (added)
- `unity/Assets/Scripts/View/Landform.cs.meta` (added)
- `unity/Assets/Scripts/View/Mood.cs` (modified)
- `unity/Assets/Scripts/View/Realm.cs` (added)
- `unity/Assets/Scripts/View/Realm.cs.meta` (added)
- `unity/Assets/Scripts/View/Sam11.View.asmdef` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/world-196.json` (added)
- `unity/Assets/StreamingAssets/Data/world-196.json.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Domain.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Domain.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/WorldMap.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/WorldMap.cs.meta` (added)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/WorldMapTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/WorldMapTests.cs.meta` (added)

### Phase 20-7 결과 (2027-01-02)

확대했을 때 성이 작아 답답하다는 사용자 의견을 받아, 성을 크게 하고 도시마다 다르게 만들었다.

| 양식 | 모습 | 도시 |
|---|---|---|
| 도읍 | 황금 기와의 궁, 세 칸 성문, 해자 | 낙양, 장안, 허창 |
| 평원 | 벽돌 성벽, 가운데 관아와 기와집 골목, 해자, 밀밭 | 업, 하비, 성도, 복양과 그 밖 |
| 물가 | 흰 성벽, 성 안의 물길과 다리, 성 밖의 나루와 배, 논 | 건업, 강하, 강릉과 그 밖 |
| 산성 | 바위를 둘러 세 겹으로 쌓은 둥근 성벽, 소나무 숲 | 한중, 파동, 강주와 그 밖 |
| 변경 | 누런 흙성, 옹성, 흙집과 마구간, 봉수대, 둥근 천막 | 무위, 천수, 금성과 그 밖 |
| 남방 | 붉은 흙벽과 나무 울타리, 초가, 야자나무, 논 | 교지, 남해와 그 밖 |

- **그 도시만의 건물**: 업은 나란히 선 높은 누대, 하비는 탑을 얹은 절, 성도와 건업은 높은 누각이 있다. 모두 기록을 본떠 간추린 모습이며 실제 배치를 대조하지 않았다.
- **참고 그림**: 그림 생성 도구로 양식마다 한 장씩 뽑아 눈으로만 보았다. 파일로 받지 않았고 저장소에도 넣지 않았다. 모델은 모두 `art/city.py`가 만든다. `art/build.sh city_ out_`으로 다시 만든다(약 22초, 41개, 합계 약 25MB).
- **크기**: 전국 지도의 성을 3.3배 이상으로 그린다. 420m에서 보면 화면 세로의 절반쯤을 차지한다. 전장의 성은 1배이고, 620~1150m로 멀어지는 동안 다른 성과 같은 크기가 된다.
- **성 밖**: 밭, 마을, 길, 나무를 땅의 높이에 맞춰 놓고, 물에 걸치거나 강 건너에 놓이는 것은 뺀다. 나루는 물가에만, 배는 물 위에만 둔다. 물가의 성이라도 곁에 강이 없으면(오, 여강, 회계) 나루 대신 길과 논을 둔다.
- **자리**: 강에 걸치던 도시는 강둑으로 물리고, 물가의 성은 정문이 강을 보게 돌렸다(`WorldMap.Settle`, `Castle.Facing`). 업은 전장의 산과 겹쳐 서북쪽으로 조금 옮겼다. 성 둘레의 땅을 고르고 가까운 산을 낮췄다.
- **나라 색**: 성을 볼 때 땅의 색이 그대로 보이도록 900m부터 2300m 사이에서 서서히 입힌다(전에는 430~1100m).
- **화면을 보고 고친 것**: 앞 단계부터 전장 서남쪽에서 산이 황하를 덮어 강이 끊겨 있었다. 강이 지나는 곳은 덮지 않게 했다. 뒤집힌 작은 지붕, 검게 보이던 밭과 해자, 판자처럼 보이던 벽돌, 산 그늘에 묻히던 무위도 고쳤다.
- **확인**: 명령줄 시험 70개, Unity 시험 101개 통과. M4 앱에서 42개 도시 모두와 34~1950m의 여러 거리, 끝까지 축소한 지도를 눈으로 보았다. 예외 없음. 새 시험은 도시마다 모델이 있는지, 성터가 평평한지, 성 밖의 것이 물에 걸치거나 땅에서 벗어나지 않는지 따진다.
- **속도** (M4, 1440×900, 다른 앱이 켜진 채, 앞 단계 빌드와 번갈아 두 번씩): 전장 전체 51·51 FPS(앞 단계 53·51), 전장의 성 바로 앞 55·55(62·59), 1700m 52·53(58·54), 끝까지 축소 48·48(46·45).
- **미검증**: 성의 크기와 모습이 마음에 드는지는 사용자 확인 대기. 앱 시작 시간, Windows.
- **알려진 점**: 전장의 땅과 강이 만나는 모서리에 작은 계단이 남아 있다. 성에 딸린 밭과 마을은 그림일 뿐이고 내정과 이어져 있지 않다.

Files:
- `art/build.py` (modified)
- `art/build.sh` (modified)
- `art/castle.py` (modified)
- `art/city.py` (added)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Models/castle.fbx` (deleted)
- `unity/Assets/Art/Resources/Models/castle.fbx.meta` (deleted)
- `unity/Assets/Art/Resources/Models/city_capital_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_capital_1.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_capital_1_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_capital_1_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_capital_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_capital_2.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_capital_2_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_capital_2_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_capital_3.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_capital_3.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_capital_3_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_capital_3_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_frontier_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_frontier_1.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_frontier_1_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_frontier_1_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_frontier_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_frontier_2.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_frontier_2_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_frontier_2_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_mountain_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_mountain_1.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_mountain_1_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_mountain_1_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_mountain_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_mountain_2.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_mountain_2_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_mountain_2_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_1.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_1_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_1_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_2.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_2_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_2_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_chengdu.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_chengdu.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_chengdu_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_chengdu_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_xiapi.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_xiapi.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_xiapi_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_xiapi_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_ye.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_ye.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_plain_ye_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_plain_ye_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_river_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_river_1.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_river_1_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_river_1_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_river_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_river_2.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_river_2_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_river_2_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_river_moling.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_river_moling.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_river_moling_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_river_moling_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_south_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_south_1.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_south_1_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_south_1_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_south_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_south_2.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/city_south_2_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/city_south_2_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/out_capital.fbx` (added)
- `unity/Assets/Art/Resources/Models/out_capital.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/out_delta.fbx` (added)
- `unity/Assets/Art/Resources/Models/out_delta.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/out_frontier.fbx` (added)
- `unity/Assets/Art/Resources/Models/out_frontier.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/out_mountain.fbx` (added)
- `unity/Assets/Art/Resources/Models/out_mountain.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/out_plain.fbx` (added)
- `unity/Assets/Art/Resources/Models/out_plain.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/out_river.fbx` (added)
- `unity/Assets/Art/Resources/Models/out_river.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/out_south.fbx` (added)
- `unity/Assets/Art/Resources/Models/out_south.fbx.meta` (added)
- `unity/Assets/Art/Resources/Shaders/Building.shader` (modified)
- `unity/Assets/Scripts/Editor/ModelImport.cs` (modified)
- `unity/Assets/Scripts/Tests/AtlasTests.cs` (modified)
- `unity/Assets/Scripts/View/Atlas.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/Castle.cs` (added)
- `unity/Assets/Scripts/View/Castle.cs.meta` (added)
- `unity/Assets/Scripts/View/Continent.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Mood.cs` (modified)
- `unity/Assets/StreamingAssets/Data/world-196.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/WorldMap.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/WorldMapTests.cs` (modified)

### Phase 20-8 결과 (2027-01-02)

전국 지도에서 내 도시로 다가가면 성 밖에 육각 땅이 보이고, 땅을 눌러 시설을 짓는다. 196년의 조조군이 허창, 진류, 낙양 세 도시로 시작한다.

| 시설 | 금 | 혼자 지을 때의 턴 (정치 97 · 60) | 얻는 것 (기준값) |
|---|---|---|---|
| 시장 | 600 | 3 · 4 | 달마다 금 130. 나루와 이웃하면 +30% |
| 농장 | 400 | 2 · 3 | 석 달마다 병량 1,600. 강가면 ×1.2, 곡창과 이웃하면 +30%, 병영과 이웃하면 +20% |
| 곡창 | 300 | 2 · 2 | 이웃한 농장의 수확 |
| 나루 | 500 | 3 · 4 | 달마다 금 60, 이웃한 시장의 금 |
| 병영 | 500 | 3 · 4 | 병사 1,600명(금 300, 1턴, 치안 −6) |
| 대장간 | 500 | 3 · 4 | 창·극·노 1,600(금 250, 2턴). 광산과 이웃하면 +50% |
| 광산 | 600 | 3 · 5 | 달마다 금 60, 이웃한 대장간의 무기 |
| 마구간 | 600 | 3 · 4 | 군마 800(금 400, 3턴). 농장과 이웃하면 +30% |

- **땅**: 들판, 강가, 산기슭을 강과 산줄기에서 계산한다. 낙양·허창 18칸, 평원과 물가의 도시 16칸, 장안과 변경·남방 13칸, 산성 11칸이다. 장안은 둘레가 산이라 도읍인데도 적다.
- **장수**: 전투에 나가지 않은 다섯(순욱, 조홍, 순유, 정욱, 전위)이 일을 맡는다. 짓기는 정치, 병사는 매력, 무기는 지력, 군마는 통솔, 순찰은 무력을 본다.
- **화면**: 땅마다 지을 수 있는 시설과 달라지는 수입이 나란히 나온다. 이웃과 이어지면 이어지는 땅이 초록으로 빛나고 이름이 붙는다. 짓는 동안에는 터를 닦는 모습이 보인다. 왼쪽 목록은 [내 도시]와 [세력]으로 나뉜다.
- **진행**: 전국 지도에 머문 채 [진행]하면 전투의 재생이 빠르게 지나간다. 대응을 [내가 선택]으로 두면 물을 때만 전장으로 갔다가 돌아온다. 전투가 끝나도 나라 살림은 이어진다.
- **만들면서 고친 것**: 병량이 지나치게 넉넉해서 도시의 기본 추수와 병사가 먹는 양을 조정했다. 산속의 가파른 칸(가장 심한 곳은 한 칸 안에서 63m)을 땅에서 뺐다. 특기로 수입을 늘리던 장수를 다른 도시로 보내면 원래 도시의 수입이 말없이 줄어서, 미리 보여 주게 했다. 끝을 알리는 창이 떠 있을 때 Enter가 뒤의 [진행]을 누르던 것을 막았다.
- **확인**: 명령줄 시험 93개, Unity 시험 127개 통과. 새 시험은 미리 본 값과 실제 값이 같은지, 같은 시드와 명령의 결과가 같은지, 시설 모델이 모두 있고 땅 위에 서는지, 부두가 물을 보는지, 시설을 짓는 땅이 물에 잠기거나 가파르지 않은지 따진다. M4 앱에서 짓기, 병사 모으기, 허물기, 순찰 카드, 추수, 도적, 전투가 끝난 뒤의 진행을 눈으로 보았다. 예외 없음.
- **속도** (M4, 1440×900, 다른 앱이 켜진 채, 앞 단계 빌드와 번갈아 두 번씩, 평균 FPS의 낮은 값과 높은 값): 다섯 거리에서 47~79, 앞 단계 43~80. 차이가 재는 오차 안이다.
- **미검증**: 재미와 수치의 균형, 실제 마우스로 쓰기 편한지는 사용자 확인 대기. 긴 진행(몇 년)의 균형과 Windows도 확인하지 않았다.
- **이번에 하지 않은 것**: 다른 나라의 살림, 모은 병사와 무기로 부대를 꾸려 내보내기, 도시 사이의 수송, 적이 시설을 부수는 것, 이긴 뒤 복양을 얻는 것, 저장. 그래서 지금 모은 병사와 무기는 쌓이기만 하고 전투에 쓰이지 않는다(Phase 21).
- **알려진 점**: 복양의 땅은 전장의 자세한 지형과 겹쳐 가파르거나 물에 잠긴 칸이 있다. 복양을 얻을 수 있게 할 때 따로 고른다.

Files:
- `art/build.py` (modified)
- `art/facility.py` (added)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Models/site_barracks.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_barracks.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_dock.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_dock.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_farm.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_farm.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_granary.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_granary.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_market.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_market.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_mine.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_mine.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_paddy.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_paddy.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_quay.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_quay.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_smithy.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_smithy.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_stable.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_stable.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_work.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_work.fbx.meta` (added)
- `unity/Assets/Art/Resources/Shaders/Plot.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Plot.shader.meta` (added)
- `unity/Assets/Scripts/Editor/ModelImport.cs` (modified)
- `unity/Assets/Scripts/Tests/AtlasTests.cs` (modified)
- `unity/Assets/Scripts/View/Atlas.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/Castle.cs` (modified)
- `unity/Assets/Scripts/View/CityDesk.cs` (added)
- `unity/Assets/Scripts/View/CityDesk.cs.meta` (added)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Estate.cs` (added)
- `unity/Assets/Scripts/View/Estate.cs.meta` (added)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/civics.json` (added)
- `unity/Assets/StreamingAssets/Data/civics.json.meta` (added)
- `unity/Assets/StreamingAssets/Data/nation-196.json` (added)
- `unity/Assets/StreamingAssets/Data/nation-196.json.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/CityLand.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/CityLand.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Civics.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Civics.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Korean.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Nation.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Nation.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/WorldMap.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/NationTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/NationTests.cs.meta` (added)

### Phase 20-9 결과 (2027-01-02)

일을 맡을 장수를 자동으로 골라 달라는 사용자 요청을 받았다. 무엇을 어디에 지을지는 사용자가 정하고, 자동은 사람 수와 장수만 고른다.

| 상황 | 자동으로 고른 결과 |
|---|---|
| 허창(순욱, 조홍)에서 시장 | 순욱 혼자. 다른 할 일이 있어 조홍을 남긴다 |
| 허창에서 곡창 | 조홍 혼자. 같은 턴에 끝나서 정치가 높은 순욱을 아낀다 |
| 장수 셋, 빈 땅이 많은 도시에서 시장 | 한 명 |
| 장수 셋, 시장을 지으면 금이 바닥나는 도시 | 둘 이상이 함께 짓는다 |
| 치안 50인 낙양에 전위와 정욱 | 정욱이 짓고 전위는 순찰에 남긴다 |
| 쉬는 장수가 없는 낙양 | 진류의 순유를 부른다. 떠나면 수입이 주는 순욱은 부르지 않는다 |

- **화면**: 장수 목록의 첫 칸이 [자동]이고 처음부터 켜져 있다. 고른 까닭이 한 줄로 나온다. 장수를 직접 누르면 자동이 꺼지고, 그 뒤로는 시설을 바꿔 보아도 고른 장수가 그대로다. [자동]을 누르면 다시 골라 준다.
- **전과 달라진 것**: 전에는 그 도시에서 능력이 가장 높은 한 명을 늘 골랐다. 도시의 할 일, 금, 치안은 보지 않았다.
- **확인**: 명령줄 시험 99개, Unity 시험 133개 통과. 새 시험 여섯 개는 위 표의 경우와, 자동으로 고르는 것이 나라의 상태를 바꾸지 않는지, 고른 대로 맡길 수 있는지 따진다. M4 앱에서 시장·농장·곡창·대장간·순찰을 눈으로 보았다.
- **미검증**: 고르는 기준이 마음에 드는지는 사용자 확인 대기. 병영 화면과 여럿이 함께 짓게 고른 화면은 보지 않았다.
- **알려진 점**: 도시에 남은 장수가 하나뿐이면 그 일이 서툴러도 그 장수를 고른다(낙양의 전위는 시장에 7턴). 다른 도시의 장수를 부르면 그 도시에 머물게 되므로, 그 결정은 사용자에게 맡긴다.

Files:
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Scripts/View/CityDesk.cs` (modified)
- `unity/Assets/StreamingAssets/Data/civics.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/Civics.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Nation.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/NationTests.cs` (modified)

### Phase 20-10 결과 (2027-01-02)

도시를 누르면 뜨는 정보창이 화면 가운데를 가려 불편하다는 사용자 의견을 받았다.

- **처음 뜨는 자리**: 왼쪽 목록의 옆(220)에서 왼쪽 목록의 아래(16)로 옮겼다. 창이 길거나 목록이 길어 겹치면 전처럼 목록 옆에 뜬다.
- **끌기**: 단추가 아닌 곳이면 어디를 잡아도 끌린다. 화면 밖으로 나가지 않고, [진행] 칸과 겹치면 비켜난다. 도시·땅·시설·나라 창이 옮긴 자리를 함께 쓴다.
- **접기**: 이름과 금·병량·병사·치안만 남는다. 접은 채로 [진행]해도 그대로이고, 다른 도시나 땅을 누르면 펴진다.
- **기록**: 오른쪽 위의 [접기]를 누르면 마지막 한 줄만 보인다. 접어도 기록은 쌓여서, 펴면 전처럼 아홉 줄까지 보인다. 전장과 전국 지도가 같은 기록을 쓴다.
- **화면을 보고 고친 것**: 창을 오른쪽 아래로 끌면 [진행] 칸이 창의 단추를 덮던 것.
- **확인**: 명령줄 시험 99개, Unity 시험 141개 통과. 새 시험은 옮긴 자리를 저장하고 그대로 읽는지, 저장한 것이 깨졌을 때 정해진 자리로 돌아가는지 따진다. M4 앱에서 네 귀퉁이로 끌고 접는 것을 눈으로 보았다.
- **미검증**: 게임을 껐다 켰을 때 자리와 접은 상태가 그대로인지는 앱으로 확인하지 않았다. 실제 마우스와 트랙패드의 느낌은 사용자 확인 대기.
- **알려진 점**: 전장의 부대 카드는 옮기거나 접을 수 없다. 창을 왼쪽 위나 오른쪽 위로 끌면 목록이나 기록을 가릴 수 있다.

Files:
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Scripts/Tests/PaneTests.cs` (added)
- `unity/Assets/Scripts/Tests/PaneTests.cs.meta` (added)
- `unity/Assets/Scripts/View/Atlas.cs` (modified)
- `unity/Assets/Scripts/View/CityDesk.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/Pane.cs` (added)
- `unity/Assets/Scripts/View/Pane.cs.meta` (added)

### Phase 20-11 결과 (2027-01-02)

농장에는 곡창이 있는데 시장에는 짝이 없고, 시장을 키우는 재미도 없다는 사용자 의견을 받았다. 같은 시설을 합치는 방식(RL-505)은 그대로 쓰지 않고, 시설을 눌러 그 자리에서 키우기로 했다.

- **역참**: 들판에 짓는 시장의 짝이다. 금이 30% 늘고(길손), 다른 도시에서 부른 장수가 오는 턴 없이 일을 시작한다. 강이 없는 도시의 시장에도 짝이 생겼다.
- **키우기**: 시장과 농장을 누르면 [큰 시장으로 키우기], [큰 농장으로 키우기]가 나온다. 짝과 이웃하고 치안이 75 이상이어야 한다. 모자라면 무엇이 모자란지 ○와 ×로 보인다. 키우는 동안에도 수입이 들어오고, 다 키우면 두 배를 거둔다. 모델도 큰 것(세 층 누각과 두 층 상점, 안채와 곳간)으로 바뀐다.
- **일 물리기**: 이번 턴에 맡긴 일은 [취소]로 금을 모두 돌려받는다. 그 뒤에는 [장수 빼기]로 한 만큼을 남기고 장수만 빼거나, 전처럼 그만둔다. 멈춘 공사는 [진행] 칸에 빨갛게 남고, 금 없이 이어서 한다. 순찰도 취소할 수 있다.
- **확인**: 명령줄 시험 105개, Unity 시험 147개 통과. 새 시험은 키우는 조건, 키우는 동안과 뒤의 수입, 취소와 환불, 장수 빼기와 잇기, 역참의 효과를 따진다. M4 앱에서 역참을 지어 허창의 시장을 키우고(미리 본 금 +182), 병영과 이웃한 농장을 키우고, 짓던 역참을 멈췄다 잇고, 순찰을 취소하는 것을 눈으로 보았다.
- **미검증**: 키우는 값(시장 금 700, 농장 금 500)과 치안 75가 알맞은지는 사용자 확인 대기. 강가의 큰 논은 모델과 시험으로만 보았고 앱 화면으로는 보지 않았다.
- **알려진 점**: 빌드가 한 번 Unity의 Burst 컴파일러 안에서 꺼졌다(Bus error). 다시 하니 됐다. 이때 `ProjectSettings.asset`의 `preloadedAssets`가 바뀐 채 남으니 되돌려야 한다.

Files:
- `art/facility.py` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Models/site_great_farm.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_great_farm.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_great_market.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_great_market.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_great_paddy.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_great_paddy.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/site_station.fbx` (added)
- `unity/Assets/Art/Resources/Models/site_station.fbx.meta` (added)
- `unity/Assets/Scripts/Tests/AtlasTests.cs` (modified)
- `unity/Assets/Scripts/View/CityDesk.cs` (modified)
- `unity/Assets/Scripts/View/Estate.cs` (modified)
- `unity/Assets/StreamingAssets/Data/civics.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/Civics.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Korean.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Nation.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/NationTests.cs` (modified)

### Phase 20-12 결과 (2027-01-02)

성벽, 검각 같은 관문, 항구에서만 벌어지는 싸움이 빠져 있다는 사용자 의견에 따라, 먼저 그 싸움터가 될 지도를 고쳤다. 만드는 동안 진류와 허창이 너무 붙어 위협적이라는 것, 강이 좁아 물 위의 싸움이 답답하겠다는 것, 건업이 안 보인다는 것을 더 들어 함께 반영했다.

- **도시**: 신야, 상용, 안정, 운남을 더해 46곳이다. 말릉은 건업으로 적고, 누르면 그때의 이름을 보여 준다.
- **넓이**: 지도를 13.0×9.6km에서 15.0×11.3km로 넓혔다. 진류와 허창은 직선 379m에서 755m로 벌어졌고, 둘 사이의 길은 산을 넘는 관도(관문)를 지나 1,030m다. 가장 가까운 두 도시는 360m(남피와 평원)에서 614m(신야와 양양)가 되었다.
- **강**: 황하는 가운데 줄기가 38m에서 76~112m로, 장강은 48m에서 가운데 줄기 약 150~210m로 넓어졌다. 복양 전장 곁의 황하는 전장에 맞춰 그대로 둔다.
- **길목**: 관문 20곳과 항구 19곳. 높은 산줄기는 관문이 있는 골짜기로만, 황하와 장강은 항구로만 지난다. 강둑의 성 여섯(강하, 강릉, 건업, 오, 파동, 금성)은 항구 노릇을 한다.
- **길**: 엔진의 `Passage`가 이웃한 도시 사이의 길 82개를 계산한다. 길목을 누르면 지나는 길이 굵게 드러나고, 막히면 얼마나 돌아가는지 나온다(검각이 막히면 한중에서 자동까지 3.8배). 도시를 누르면 이웃 도시와 거치는 길목이 보인다.
- **확인**: 명령줄 시험 113개, Unity 시험 156개 통과. 관문의 양옆이 산이나 강으로 막혔는지, 지나는 쪽은 트였는지, 항구 앞에 물이 있는지도 따진다. M4 앱에서 전국 지도와 여러 길목을 눈으로 보았다. 첫 화면까지 약 7초, 전국 지도에서 52~89 FPS(1440×900).
- **미검증**: 도시 사이의 거리와 강의 너비가 마음에 드는지는 사용자 확인 대기. 관문과 항구의 이름과 자리는 사료와 대조하지 않았다.
- **알려진 점**: 지금은 지도에 보일 뿐이고, 부대가 길목을 지나며 싸우는 것은 Phase 20-13부터다. 셰이더의 값을 `Properties`에 적지 않으면 같은 셰이더를 쓰는 두 재질이 첫 재질의 값으로 함께 그려진다(고른 길이 강조되지 않던 까닭).

Files:
- `art/build.py` (modified)
- `art/post.py` (added)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Models/post_pass_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/post_pass_1.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/post_pass_1_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/post_pass_1_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/post_pass_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/post_pass_2.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/post_pass_2_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/post_pass_2_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/post_port_1.fbx` (added)
- `unity/Assets/Art/Resources/Models/post_port_1.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/post_port_1_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/post_port_1_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/post_port_2.fbx` (added)
- `unity/Assets/Art/Resources/Models/post_port_2.fbx.meta` (added)
- `unity/Assets/Art/Resources/Models/post_port_2_far.fbx` (added)
- `unity/Assets/Art/Resources/Models/post_port_2_far.fbx.meta` (added)
- `unity/Assets/Art/Resources/Shaders/Road.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Road.shader.meta` (added)
- `unity/Assets/Scripts/Tests/AtlasTests.cs` (modified)
- `unity/Assets/Scripts/View/Atlas.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/Castle.cs` (modified)
- `unity/Assets/Scripts/View/Continent.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Outpost.cs` (added)
- `unity/Assets/Scripts/View/Outpost.cs.meta` (added)
- `unity/Assets/Scripts/View/Realm.cs` (modified)
- `unity/Assets/Scripts/View/Roads.cs` (added)
- `unity/Assets/Scripts/View/Roads.cs.meta` (added)
- `unity/Assets/StreamingAssets/Data/world-196.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/CityLand.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Domain.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Passage.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Passage.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/Survey.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Survey.cs.meta` (added)
- `unity/Packages/com.sam11.core/Runtime/WorldMap.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/PassageTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/PassageTests.cs.meta` (added)
- `unity/Packages/com.sam11.core/Tests/WorldMapTests.cs` (modified)

### Phase 20-13 결과 (2027-01-02)

성이 가만히 맞기만 하던 것을, 다가온 적을 먼저 쏘게 바꿨다.

- **규칙**: 성 주인의 차례가 끝날 때 성벽에서 두 칸 안의 적 하나를 쏜다. 성벽에 가까운 부대, 병력이 많은 부대 순이다. 늘 맞고 대응을 묻지 않는다. 난수가 없어 미리 본 대로 된다.
- **화면**: 부대를 고르거나 적 성을 누르면 화살이 닿는 칸에 붉은 빗금이 보인다. [진행] 칸에 어느 성이 누구를 얼마나 쏠지 나온다. 성벽과 맞는 부대가 함께 보이게 시점을 옮겨 재생한다.
- **시점**: 싸움이 화면 위쪽에서 벌어지면 떠오르는 글자가 잘려, 시점이 따라가기 시작하는 높이를 낮췄다.
- **균형**: 사격을 넣자 조조군의 승률(장수가 알아서)이 58%에서 39%로 떨어졌다. 복양의 성벽을 7,500에서 6,500으로 낮춰 54%로 되돌렸다. 300판씩 잰 값은 맞받아치기만 56%, 굳게 지키기만 73%, 흘려 물러나기만 62%, AI끼리 39%다. 굳게 지키기만 고집하는 쪽이 여전히 높다.
- **확인**: 명령줄 시험 119개, Unity 시험 162개 통과. M4 앱에서 하후돈을 빗금 칸에 세워 안내(−358)와 실제 피해(358)가 같은 것을 보았다.
- **미검증**: 사격의 세기(수비병 8,000 이상이면 평지에서 약 360)가 알맞은지는 사용자 확인 대기.

Files:
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Shaders/Ground.shader` (modified)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/HexPaint.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-puyang.json` (modified)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Events.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)

### Phase 20-14 결과 (2027-01-02)

호로관을 두고 조조군 네 부대가 여포군 여섯 부대를 막는 전장을 만들었다. 지키는 쪽과 치는 쪽을 모두 맡을 수 있다.

- **거점**: 엔진의 도시와 관문을 `Stronghold` 하나로 묶었다. 관문은 주인의 부대가 지나가되 멈추지 못하고, 바깥에서는 부대 둘만 붙을 수 있다.
- **성벽의 규칙**: 성벽 너머로 쏘면 피해가 절반이다. 안쪽에 붙어 선 노병은 성벽에 올라 세 칸까지 쏘고 피해가 1.5배다. 호로관의 성벽은 두꺼워 맨손 공성의 피해가 절반이다.
- **맡기기**: [이곳을 지키기]를 넣었다. 노병은 안쪽에 서고, 성한 창병과 극병은 앞을 막고, 많이 다치면 들어가 수비병이 된다.
- **전장 고르기**: 전국 지도에서 호로관이나 복양을 누르면 싸움을 시작하는 단추가 있다. 전장을 바꾸거나 [이 전투만 다시]를 눌러도 나라 살림과 날짜는 이어진다.
- **화면**: 관문 모델을 전장의 땅에 맞춰 세우고, 성벽이 타고 오르는 비탈과 낮은 남쪽 산을 만들었다. 부대는 성문을 좁은 대열로 지난다. 위쪽의 날짜는 이제 나라 살림의 날짜를 따른다.
- **균형**: 300판씩 잰 값으로, 지키는 조조군의 승률은 AI끼리 48%, 장수가 알아서 48%, 맞받아치기만 29%, 굳게 지키기만 63%, 물러나기만 42%, 집중 안 함 28%다. 치는 여포군은 장수가 알아서 66%, 맞받아치기만 77%, 굳게 지키기만 19%, 물러나기만 35%다. 지키는 쪽에 노병이 없으면 40%, 한 부대면 51%, 두 부대면 46%다.
- **확인**: 명령줄 시험 126개, Unity 시험 172개 통과. M4 앱에서 지키기를 맡기고 패배까지 한 판을 진행했고, 전장을 세 번 바꿔 보았다. 관문 밖으로 나간 하후연 부대는 한 턴 만에 무너졌다.
- **미검증**: 지키는 쪽과 치는 쪽의 난이도와 재미(M-43)는 사용자 확인 대기. 지키기로 승리하는 화면은 앱에서 직접 보지 않았다.

Files:
- `core-tests/Balance.cs` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Scenes/Battlefield.unity` (modified)
- `unity/Assets/Scripts/Tests/AtlasTests.cs` (modified)
- `unity/Assets/Scripts/Tests/GateTests.cs` (added)
- `unity/Assets/Scripts/View/Atlas.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/Battles.cs` (added)
- `unity/Assets/Scripts/View/Castle.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/Continent.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Ground.cs` (modified)
- `unity/Assets/Scripts/View/Outpost.cs` (modified)
- `unity/Assets/Scripts/View/Scatter.cs` (modified)
- `unity/Assets/Scripts/View/Troops.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-hulao.json` (added)
- `unity/Assets/StreamingAssets/Data/battle-puyang.json` (modified)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Movement.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Orders.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/TestBattle.cs` (modified)

### Phase 20-15 결과 (2027-01-02)

사용자가 전장을 확대해 볼 때 장수 초상화가 흐리다고 했다. 원본은 384픽셀로 충분했지만, 상반신 전체를 30픽셀로 줄여 넣어 얼굴이 12픽셀 남짓이었다.

- **얼굴만**: 이름표, 부대 목록, 카드의 주장·부장 줄에는 얼굴만 잘라 넣는다. 48장의 구도가 거의 같아 틀 하나로 자른다. 카드의 큰 초상화는 상반신 그대로다.
- **크기**: 이름표의 초상화는 멀리서 34, 가까이서 76까지 커진다.
- **선명도**: 줄인 그림을 만들 때 붓선이 덜 뭉개지는 방식을 쓰고, 한 단계 또렷한 그림을 고르게 했다.
- **확인**: Unity 시험 172개 통과. M4 앱에서 2880×1800으로 찍어 전과 견주었다.

Files:
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Portraits/cao_cao.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/cao_hong.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/cao_ren.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/cao_xing.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/chen_deng.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/chen_gong.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/chen_gui.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/chen_ji.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/chen_lan.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/cheng_yu.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/dian_wei.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/gao_shun.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/guan_ping.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/guan_yu.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/guo_jia.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/han_yun.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/hao_meng.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/hou_cheng.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/ji_ling.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/jian_yong.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/lei_bo.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/li_dian.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/li_feng.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/liu_bei.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/liu_pi.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/liu_xun.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/lu_bu.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/mi_zhu.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/qiao_rui.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/song_xian.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/sun_qian.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/wei_xu.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/xiahou_dun.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/xiahou_yuan.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/xu_chu.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/xun_you.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/xun_yu.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/yan_xiang.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/yang_hong.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/yu_jin.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/yuan_shu.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/yue_jin.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/zang_ba.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/zhang_fei.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/zhang_liao.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/zhang_xun.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/zhao_yun.jpg.meta` (modified)
- `unity/Assets/Art/Resources/Portraits/zhou_cang.jpg.meta` (modified)
- `unity/Assets/Scripts/Editor/ModelImport.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)

### Phase 20-16 결과 (2027-01-02)

사용자가 보는 재미를 키우고 싶다며 수묵화풍과 갈필 윤곽선을 시험해 보자고 했다. 시험 화면을 보고 "이런 방향으로 가자"고 정했다.

- **화풍 셋**: 위쪽의 [화풍] 단추나 V 글쇠로 사실, 담채, 수묵을 차례로 바꾼다. 처음에는 담채다. 고른 화풍은 `PlayerPrefs`에 남는다.
- **붓선**: 깊이와 면이 꺾이는 곳, 물가에 선을 긋는다. 누르는 힘과 마른 먹의 무늬 때문에 굵기가 고르지 않고 군데군데 갈라진다. 가까우면 굵고 멀면 가늘다. 전국 지도에서는 산줄기와 강, 해안의 큰 선만 남는다.
- **먹과 종이**: 잔무늬를 붓 자국으로 뭉치고, 밝기를 몇 층의 먹으로 나눈다. 무늬는 땅에 붙어 있다. 먼 곳과 깊은 물은 종이의 여백으로 남는다.
- **알아보기**: 병사, 깃발, 이동 칸과 공격 칸의 색은 수묵에서도 남긴다. 밝아진 바탕에 맞춰 정보창을 조금 더 짙게, 옅어진 기록 줄을 조금 더 또렷하게 했다.
- **속도** (M4, 2880×1790, 한 번 켜서 화풍을 번갈아 가며 전장 세 번, 전국 지도 두 번): 전장은 사실 58, 담채 48, 수묵 48 FPS. 전국 지도는 사실 51, 담채 43, 수묵 42 FPS. 한 장마다 3.6~3.8ms를 더 쓴다. 처음에는 전장에서 약 7ms였고, 붓 자국을 작은 그림에서 만들어 줄였다. 같은 화면이라도 오래 켜 두면 느려져, 켤 때마다 값이 10장 넘게 달라진다.
- **확인**: 명령줄 시험 126개, Unity 시험 174개 통과. M4 앱에서 복양, 호로관, 전국 지도를 찍어 보고 담채로 한 턴을 진행했다. 움직일 때 무늬가 어지럽지 않은지는 사용자가 볼 것(M-44).

Files:
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Shaders/Arrow.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Banner.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Building.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Foliage.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Grass.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Ink.shader` (added)
- `unity/Assets/Art/Resources/Shaders/Mark.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Passes.hlsl` (modified)
- `unity/Assets/Art/Resources/Shaders/Soldier.shader` (modified)
- `unity/Assets/Scripts/Tests/BrushworkTests.cs` (added)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/Brushwork.cs` (added)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)

### Phase 20-17 결과 (2027-01-02)

- **배 타기**: 강 위에 있으면 배를 탄 것이다. 제 편 항구에서 타고 모래톱이나 제 편 항구에 내린다. 타고 내리는 규칙은 `Movement.CanStep` 하나에 있고 이동 범위, 길 찾기, 맡긴 일, AI가 함께 쓴다. 배 위에서는 더 다치고 노병만 제 힘을 낸다. 배에서 성을 칠 수 있지만 함락은 뭍에 내린 부대만 한다.
- **연진 공방**: 전국 지도의 황하를 24×19칸에 옮긴 가상의 싸움이다. 전국 지도에서 연진을 눌러 조조군으로 지키거나 여포군으로 건너가 친다. 여포군은 배에서 시작하고 12턴 안에 항구를 빼앗아야 한다.
- **화면**: 부대가 깊은 물에 들어서면 배 세 척에 나눠 타고, 물이 얕아지면 내린다. 모래톱은 완만한 모래이고 나머지 강둑은 가파르다. 물 위에도 칸과 이동 범위를 그린다. 카드에 배를 탄 부대, 모래톱, 항구가 하는 일을 적고, 배 위라서 못 쓰는 전법은 이유를 보인다. 물러나 보면 전장의 강이 전국 지도의 황하와 이어진다.
- **찾아서 고친 오류**: (1) 여포군을 고르면 첫 [진행]이 조조군의 차례를 아무 일 없이 넘겼다. 이제 시작하자마자 조조군이 먼저 움직인다. 세 전장 모두 해당했다. (2) 지키기를 맡은 부대가 제 편 거점을 치려다 멈추는 일이 있었다. (3) 전장 밖의 숲이 줄무늬로 늘어났다. (4) 공성 미리보기가 다가가서 칠 자리가 아니라 지금 자리로 셈했다.
- **승률** (300판, 조조군/여포군): AI끼리 41/59, 조조군을 지휘하면 52/48, 여포군을 지휘하면 47/53, 가운데 8턴. 대응 하나만 고집하면 조조군은 굳게 지키기 59%, 흘려 물러나기 16%다. 물러나면 모래톱을 내주기 때문이다. 여포군은 물러나기 69%, 굳게 지키기 15%다. 호로관은 (2)를 고친 뒤 AI끼리 41/59에서 48/52가 되었다.
- **속도** (M4, 2880×1790, 담채): 연진 67, 물 위 56, 물러나서 47 FPS. 같은 자리에서 복양은 60, 52, 42 FPS다.
- **시험 도구**: `core-tests/run.sh watch yanjin 3`은 한 판을 글로 보여 주고, `balance 300 yanjin`은 그 전장만 잰다.
- **확인**: 명령줄 시험 135개, Unity 시험 189개 통과. M4 앱에서 배로 건너 모래톱에 내리기, 항구에서 배 띄우기, 배에서 항구 치기, 전국 지도에서 연진 고르기를 해 보았다. 끝까지 한 판을 해 보는 것과 재미는 사용자가 볼 것(M-45). 여러 배가 움직일 때 눈에 거슬리지 않는지도 함께 본다.

Files:
- `art/build.py` (modified)
- `art/post.py` (modified)
- `art/ship.py` (added)
- `core-tests/Balance.cs` (modified)
- `core-tests/TestRunner.cs` (modified)
- `core-tests/Watch.cs` (added)
- `core-tests/run.sh` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Models/post_port_1_field.fbx` (added)
- `unity/Assets/Art/Resources/Models/post_port_2_field.fbx` (added)
- `unity/Assets/Art/Resources/Models/ship.fbx` (added)
- `unity/Assets/Art/Resources/Models/ship_far.fbx` (added)
- `unity/Assets/Art/Resources/Shaders/Building.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Ground.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Hexes.hlsl` (added)
- `unity/Assets/Art/Resources/Shaders/Water.shader` (modified)
- `unity/Assets/Scripts/Tests/PortTests.cs` (added)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/Battles.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Ground.cs` (modified)
- `unity/Assets/Scripts/View/HexPaint.cs` (modified)
- `unity/Assets/Scripts/View/Marks.cs` (modified)
- `unity/Assets/Scripts/View/Outpost.cs` (modified)
- `unity/Assets/Scripts/View/Troops.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-yanjin.json` (added)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/HexMap.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Movement.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/TestBattle.cs` (modified)

### Phase 20-18 결과 (2027-01-02)

- **짓기**: 뭍에 선 부대의 카드에 [화살탑 (남은 2)]와 [쇠사슬 (남은 1)]이 있다. 누르면 이번 턴에 지을 수 있는 칸이 초록색이 되고, 그 칸을 누르면 하는 일과 내구, 탑의 화살이 닿는 칸을 보여 준 뒤 [다가가서 짓기]를 묻는다. 짓는 동안은 뼈대와 말뚝만 서고, 다음 제 차례에 다 지어진다. 쇠사슬은 물목의 어느 칸을 눌러도 물목 전체를 막는다.
- **화살탑의 사격**: 성의 사격과 같은 계산을 `IShooter` 하나로 함께 쓴다. 누구를 쏠지는 [진행] 위의 요약에 미리 보인다. 배를 탄 적에게는 1.5배다.
- **부수기**: 적의 시설을 누르면 깎을 내구나 "한 번에 끊깁니다!"를 미리 보이고 [다가가서 부수기]나 [다가가서 끊기]를 묻는다. 맡긴 부대와 AI는 길을 막는 시설을 부수는 데 드는 턴만큼 먼 길로 셈해, 부술지 돌아갈지를 정한다. AI도 물목에 쇠사슬을 치고 강둑에 탑을 짓는다.
- **고친 것**: 여포군의 병력을 늘린 뒤로 고순이 짓는 중인 쇠사슬을 매번 혼자 한 번에 끊어, AI끼리 싸우면 쇠사슬이 한 번도 완성되지 않았다. 쇠사슬의 내구를 1800에서 2200으로 올려 두 부대가 힘을 모아야 한 턴에 끊게 했다.
- **연진의 승률** (300판, 조조군/여포군): AI끼리 58/42, 조조군을 지휘하면 61/39, 여포군을 지휘하면 55/45, 가운데 9턴. 대응 하나만 고집하면 조조군은 굳게 지키기 60%, 흘려 물러나기 18%이고, 여포군은 25%와 65%다. 지키는 쪽에 시설이 생긴 만큼 여포군 여섯 부대의 병력을 500씩 늘렸다. 복양과 호로관은 시설이 없어 그대로다.
- **속도** (M4, 2880×1790, 담채): 같은 자리에서 시설이 없을 때 63.9, 탑과 쇠사슬을 세운 뒤 62.0 FPS.
- **확인**: 명령줄 시험 147개, Unity 시험 208개 통과. M4 앱에서 탑과 쇠사슬 짓기, 탑의 사격, 배로 쇠사슬 끊기, 배에서 탑 무너뜨리기를 해 보았고, 지키는 쪽으로 한 판을 승패까지 자동으로 넘겨 오류가 없음을 보았다. 어느 쪽을 막을지 고민이 되는지와 재미는 사용자가 볼 것(M-46).

Files:
- `art/build.py` (modified)
- `art/works.py` (added)
- `core-tests/Balance.cs` (modified)
- `core-tests/Watch.cs` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Models/work_boom.fbx` (added)
- `unity/Assets/Art/Resources/Models/work_chain.fbx` (added)
- `unity/Assets/Art/Resources/Models/work_pile.fbx` (added)
- `unity/Assets/Art/Resources/Models/work_tower.fbx` (added)
- `unity/Assets/Art/Resources/Models/work_work.fbx` (added)
- `unity/Assets/Scripts/Tests/BarrierTests.cs` (added)
- `unity/Assets/Scripts/View/Barriers.cs` (added)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/HexPaint.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-yanjin.json` (modified)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Events.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Movement.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Orders.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Works.cs` (added)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/TestBattle.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/WorkTests.cs` (added)

## Phase 21 — C# 규칙 엔진 2: 거점·내정·인물·작전·외교·AI (예정)

Refs: RQ-21, RQ-25, RQ-26, RQ-28, RQ-30, RQ-38, DC-22, DC-24, DC-27, DC-29, DC-31, DC-33, M-21, M-25, M-26, M-28, M-30, M-40

진입 조건은 Phase 20 완료와 규칙서 4~6장 대조 완료다.

- [ ] 도시·관문·항구의 소유와 병력, 성벽과 길목의 싸움(RQ-38)을 구현하고, Phase 20-8의 나라 살림을 AI 세력까지 넓힌다. 성에서 부대를 꾸려 내보내고, 빼앗은 도시의 살림을 이어받는다.
- [ ] 충성과 등용, 포로, 관직을 구현한다.
- [ ] Phase 20의 시험 결과에 따라 병과 진화를 창병, 극병, 검병과 이름난 장수의 4단계까지 넓힌다.
- [ ] 장수 작전 세 가지와 부대에서 빠진 장수의 능력 계산을 구현한다.
- [ ] 즉각 외교와 역제안, 신용, 포로 교환을 구현한다.
- [ ] 본 정보만으로 거점을 지키고 공격하며 작전과 외교를 쓰는 AI를 만든다.

종료 조건은 AI끼리 여러 시드로 끝까지 진행해 멈춤, 일방적인 초반 붕괴, 휴전 남용이 없는 것이다.

## Phase 22 — Unity 첫 플레이 판: 중원 6도시 (예정)

Refs: RQ-20, RQ-21, RQ-22, RQ-24, RQ-25, RQ-26, RQ-27, RQ-28, DC-21, DC-23, DC-24, DC-25, DC-26, M-21, M-22

진입 조건은 Phase 21 완료다.

- [ ] 새 규칙 엔진을 Unity 화면에 연결하고 조작, 정보 표시, 저장을 만든다.
- [ ] 안개, 추정 정보, 장수 작전, 협상 화면을 만든다.
- [ ] 전투와 이동, 땅의 변화를 엔진 이벤트로 재생한다.

종료 조건은 사용자가 M4 Mac에서 한 판을 시작해 끝까지 하는 것이다.

## Phase 23 — Unity 첫 플레이 판 Test Hardening (예정)

Refs: RQ-20, RQ-21, RQ-22, RQ-24, RQ-25, RQ-26, RQ-27, RQ-28, RQ-29, RQ-30, DC-24, DC-27, M-21, M-22, M-24, M-25, M-26, M-27, M-28, M-29, M-30

진입 조건은 Phase 22 완료다.

- [ ] 경계 상황, 저장 파일 호환, 긴 진행의 안정성을 시험한다.
- [ ] AI와 미리보기가 안개 속 정보를 새어 나가게 하지 않는지 시험한다.

종료 조건은 전체 자동 시험 통과다.

## Phase 24 — Unity 첫 플레이 판 Integration Test (예정)

Refs: RQ-20, RQ-21, RQ-22, RQ-23, RQ-24, RQ-25, RQ-26, RQ-27, RQ-28, RQ-29, RQ-30, DC-23, DC-25, DC-26, M-21, M-22, M-24, M-25, M-26, M-27, M-28, M-29, M-30

진입 조건은 Phase 23 완료다.

- [ ] macOS 빌드로 새 게임부터 승패까지 확인한다.

종료 조건은 M-21, M-22, M-24~M-30 통과다. Steam 출시 점검(M-23)은 출시 준비 때 따로 한다.
