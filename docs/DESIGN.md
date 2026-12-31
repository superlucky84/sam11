# 설계와 결정 기록

## 확정 결정 사항

- [x] DC-1 · RQ-1 · M-1 — **저작권 클린 오리지널 설계**: 역사/연의 퍼블릭 도메인 인물·지명만 사용하며, 능력치 공식·특기 명칭/설명·맵 좌표·수묵화 에셋을 모두 독자 제작한다. 기존 `lab/` 및 `tests/lab.cjs`는 피벗 시점에 삭제하고 Git 히스토리(`a5196f1`)에만 보존한다.
- [x] DC-2 · RQ-2, RQ-10 · M-2, M-10 — **기술 스택 및 계층 분리**: `TypeScript + Vite + HTML5 Canvas(2D 수묵화 렌더링) + React(HUD/패널) + Vitest`를 사용한다. 시뮬레이션 엔진(`src/core/`)은 브라우저·DOM·Canvas에 일절 의존하지 않는 순수 함수/상태 전이 구조로 분리해 헤드리스 AI 시뮬레이션과 빠른 단위 테스트를 보장한다. 추후 Tauri 패키징만으로 M4 네이티브 앱 전환이 가능하다.
- [x] DC-3 · RQ-3 · M-3 — **MVP 맵 및 오리지널 DB 스키마**: Pointy-top Axial 좌표계(`q, r`) 기반 32×24 중원 헥스 맵(도시 6개: 허창·진류·복양·소패·수춘·여남)과 JSON 스키마(`src/data/officers.json`, `cities.json`, `traits.json`, `scenario-zhongyuan.json`)를 사용한다. 장수는 통솔·무력·지력·정치·매력(1~100), 5병과 적성(S/A/B/C), 오리지널 특기 1개를 가진다.
- [x] DC-4 · RQ-4 · M-4 — **턴·행동력(AP)·구획 흡수 합병 모델**: 1턴 = 10일(상순/중순/하순), 매달 1일(상순)에 금·병량 수입과 행동력 회복을 정산한다. 각 도시는 10~14개의 개발 구획 헥스를 가지며, 동일 시설을 인접 구획에 건설하거나 합병 명령을 실행하면 Lv1→Lv2→Lv3로 통합되어 산출 효율이 상승한다.
- [x] DC-5 · RQ-5, RQ-6 · M-5, M-6 — **전투·ZOC·전법·화계 규칙**: 부대는 주장 1명 + 부장 최대 2명으로 편성하며 부대 능력치는 편성 장수 중 각 항목 최고치를 계승한다. 적 부대 인접 헥스는 ZOC로 이동을 중단시킨다. 기력을 소모해 병과별 전법(강제 이동·범위 타격·혼란 등)을 발동하며, 화계/화구 점화 시 풍향과 인접 화구 그래프를 BFS로 계산해 연쇄 폭발과 실시간 연쇄 미리보기를 동일 엔진 함수로 제공한다.
- [x] DC-6 · RQ-7 · M-7 — **이벤트 훅 기반 특기 아키텍처**: 특기는 하드코딩 분기가 아닌 레지스트리 + 훅(`onTurnStart`, `onDomesticYield`, `onMoveCost`, `onAttackCalc`, `onDefenseCalc`, `onTacticCheck`, `onFireSpread`, `onCapture`)으로 구현한다. MVP에서 오리지널 특기 30종을 등록하고, 향후 80~100종 확장 시 레지스트리 추가만으로 동작하도록 유지한다.
- [x] DC-7 · RQ-8, RQ-10 · M-8, M-10 — **계층형 Utility AI**: AI 세력은 ① 세력 전략(공격/방어/내정 우선 도시 선정) → ② 도시 내정/징병/출진 결정 → ③ 부대 전술(이동·전법·화계·집중 공격·퇴각 점수화)의 3단계 Utility AI로 동작한다. 시드 기반 결정론적 RNG(`Mulberry32`)를 사용해 AI vs AI 50턴 자동 시뮬레이션에서 크래시·무한루프·교착이 없는지 자동 검증한다.
- [x] DC-8 · RQ-9 · M-9 — **2D 수묵화 렌더링 및 AI 에셋 전략**: 고해상도 DPR(`devicePixelRatio`) 대응 Canvas 2D로 한지 질감·먹선 등고선·수묵 지형·부대 깃발·전법/화염 이펙트를 렌더링한다. 대표 장수 8~12명의 오리지널 수묵화 초상화와 한지 텍스처는 내장 AI 이미지 생성 도구로 제작해 `public/assets/`에 정적 배치하고, 나머지 장수는 세력 색+한자 성씨 낙관 초상화로 일관된 폴백을 제공한다.

## 미결 사항 (TBD)

- [ ] DC-9 · RQ-1 · M-1 — **정식 오리지널 타이틀 확정 (TBD)**: MVP 구현 완료 후 상표 충돌 없는 독자 한글/영문 타이틀을 확정한다(현재 코드네임 `sam11`).
- [ ] DC-10 · RQ-2 · M-2 — **macOS 네이티브 앱 패키징 시점 (TBD)**: 브라우저 MVP 검증 후 Tauri 기반 macOS `.app` 번들링을 후속 마일스톤에서 결정한다.
- [ ] DC-11 · RQ-9 · M-9 — **효과음/BGM 파이프라인 (TBD)**: MVP 이후 Web Audio 기반 타격·화염 효과음 및 동양풍 배경음 추가 여부를 결정한다.

## 아키텍처 경계

```text
src/
  core/
    hex.ts          # Axial 좌표, 거리, 경로탐색(A*), ZOC, 시야
    types.ts        # GameState, City, Unit, Officer, Trait, Command, EventLog
    rng.ts          # 시드 기반 결정론적 난수
    traits.ts       # 이벤트 훅 기반 오리지널 특기 30종 레지스트리
    domestic.ts     # 턴 정산, AP, 개발 구획 건설 및 Lv1~3 흡수 합병, 모병/훈련/치안/수송
    combat.ts       # 부대 편성, 5병과 상성, 전법, 회심, 강제 이동, 공성/점령
    fire.ts         # 화계, 화구 설치, 풍향 확산, 연쇄 폭발 및 미리보기 계산
    ai.ts           # 3단계 Utility AI (전략/내정/전술)
    engine.ts       # 불변/결정론적 Command -> Event 적용, 승패 판정, 저장/복원 직렬화
  data/
    traits.json
    officers.json
    scenario-zhongyuan.json
  ui/
    canvas/         # 2D 수묵화 헥스 맵 렌더러, 카메라 팬/줌, 미리보기 오버레이, 이펙트
    components/     # 상단 턴/AP 바, 도시/내정 모달, 출진 편성 모달, 부대 명령 HUD, 전투 로그
    store.ts        # 엔진 상태 연결 및 localStorage 저장/불러오기
public/
  assets/
    portraits/      # 대표 장수 8~12명 오리지널 AI 수묵화 초상화
    textures/       # 수묵 한지 배경 텍스처
tests/
  core/             # 헥스/내정/전투/화계/특기/AI 단위 및 50턴 시뮬레이션 테스트
```

## 계약 불변식

1. `src/core/`는 DOM/Window/Canvas import를 금지한다.
2. UI의 공격·전법 예상 피해와 화계 연쇄 미리보기는 반드시 `src/core/`의 실제 판정 함수를 호출해 표시와 실제 결과의 불일치를 방지한다.
3. 모든 게임 상태는 JSON 직렬화/역직렬화가 가능하며, 저장 후 재로드 시 동일한 시드·상태를 복원한다.
4. `public/assets/`와 `src/data/`에는 제3자 저작물이나 원판 게임 추출 데이터를 일절 포함하지 않는다.
