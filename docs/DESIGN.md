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
- [x] DC-12 · RQ-11 · M-11 — **잔여 이동력(`remainingMove`) 상태 추적**: `UnitState`에 `remainingMove: number`를 도입한다. 턴 시작·출진 시 `moveBudget`으로 초기화하고, `moveUnit` 실행 시 실제 경로 비용(`path.cost`)을 차감하며, ZOC 정지 시 `remainingMove = 0`으로 소진한다. `getUnitReachableHexes`는 항상 `unit.remainingMove`를 예산으로 사용해 한 턴 무한 이동을 차단한다.
- [x] DC-13 · RQ-12 · M-12 — **다인 협력 내정(1~3명) 및 공용 미리보기 함수**: `domestic.ts`의 `buildFacility`, `mergeFacilities`, `recruitTroops`, `trainTroops`, `patrolCity`, `transportResources`가 `officerIds: string[]`(1~3명)을 받고, UI와 100% 동일한 공식을 사용하는 `previewDomesticAction` 함수를 노출한다. 주 담당 장수 능력치 + 부 담당 장수 협력 가중치(각 35%) + 참여 장수 특기 보너스를 합산해 장수별·조합별 효과 차이를 실행 전에 수치로 비교한다.
- [x] DC-14 · RQ-13 · M-13 — **인사 명령 3종 및 정렬 가능 장수 선택 모달**: `transfer_officer`(도시 간 전출, AP 10), `reward_officer`(포상, 금 150, 충성 +12, AP 10), `search_city`(탐색, AP 15, 지력·매력 기반 금/병량 발견 및 치안·사기 보너스)를 추가한다. 모든 내정·인사·출진 모달은 공통 장수 테이블/카드 컴포넌트에서 큰 초상화(48~56px), 능력치 정렬(통솔·무력·지력·정치·매력·병과적성), 특기 설명을 제공한다.
- [x] DC-15 · RQ-14 · M-14 — **2.5D 지형 굴곡·와이드 줌 LOD·애니메이션 렌더러**: `InkMapCanvas`는 단일 원맵 전장(별도 전투 화면 없음)에서 사선 투영(`yScale = 0.78`)과 타일 고도(강 함몰 · 평지 · 숲 · 산악 절벽/능선 · 성곽 단상) 기반의 **2.5D 지형 굴곡**을 행 순서(back-to-front)로 렌더링하고, 향후 중국 전도 확장을 대비한 뷰포트 컬링과 넓은 줌 범위(`0.40x ~ 2.40x`)를 지원한다. ① `move_unit` 시 경로 보간 이동 + 행군 바운스 + 흙먼지 파티클, ② 공격·돌격 시 가속 돌진·화면 흔들림·타격/화염 파티클·피해 팝업·장수 수묵화 컷인, ③ `camera.zoom >= 1.1`에서 병력 비례 병종별 병사 군집(2~12명 + 선두 장수 + 깃발) LOD 전환.
- [x] DC-16 · RQ-15 · M-15 — **도시 발전도 3단계 성곽 진화 모델**: `getCityDevelopmentTier(city)`를 코어에 정의한다(총 시설 레벨 합계 0~3: Lv1 소성, 4~8: Lv2 중성 석성, 9+: Lv3 대성 누각). AI 수묵화 성곽 일러스트 2단계(`public/assets/cities/castle_lv1.jpg`, `castle_lv2.jpg`)와 대성 누각 수묵화 일러스트(`castle_lv3.svg`, 이미지 생성 쿼터 해제 시 AI JPEG 교체 가능)를 도시 상세 패널 헤더에 노출하고, 헥스 맵 위 2.5D 성곽 렌더링도 등급에 따라 성벽·망루·지붕 겹수 디테일을 단계적으로 확장한다.
- [x] DC-17 · RQ-16 · M-16 — **전 도시 인물 초상화 시각화**: 12종의 오리지널 AI 수묵화 초상화(`public/assets/portraits/*.jpg`)를 전 UI(도시·내정·인사·출진·부대·전법 컷인)에 크게 노출하고, 나머지 36명 장수에는 무장/모사/기병 원형별 수묵화 흉상 실루엣 + 세력 색 의복 + 한자 낙관을 결합한 커스텀 SVG 초상화를 적용한다(이미지 생성 쿼터 해제 후 추가 AI 초상화로 점진 교체).
- [x] DC-18 · RQ-17 · M-17 — **전장 부대 대표장수 초상화 메달리온**: `InkMapCanvas`에 초상화 이미지 캐시(`Map<string, HTMLImageElement>`)를 두고, 출진한 모든 야전 부대의 좌측 상단에 세력 색 테두리를 두른 주장 초상화 프레임(전략 뷰 22px / LOD 뷰 26px)을 렌더링한다. 래스터 초상화가 없는 장수도 Canvas 수묵화 원형 흉상+한자 낙관으로 그려 48명 전 장수의 얼굴이 전장 부대 옆에 표시되게 한다.
- [x] DC-19 · RQ-18 · M-18 — **부대 목표(`UnitOrder`) 엔진 및 장애물 자동 교전**: `UnitState.order: UnitOrder | null`(`attack_city` | `destroy_unit`)와 `src/core/orders.ts`의 결정론적 실행기(`executeUnitOrder`)를 도입한다. `march_unit`에 `order`가 지정되면 목표 방향에 가장 가까운 빈 칸으로 출진 후 즉시 첫 턴 임무를 수행하며, 이후 `execute_unit_order` 수동 트리거 또는 `end_turn` 직전 미행동 목표 부대를 자동 실행한다. 행군 중 적 ZOC에 걸리거나 사거리 내에 다른 적 부대와 조우하면 장애물로 판단해 유리한 전법 또는 일반 공격으로 자동 교전하고, 목표 달성(도시 점령/목표 부대 섬멸) 시 목표를 자동 해제한다. 구버전 세이브는 `order = null`로 마이그레이션한다.
- [x] DC-20 · RQ-19 · M-19 — **Three.js WebGL 3D 수묵 산수 지형(HD-2D) 렌더러**: `src/core/`는 100% 불변·DOM/WebGL 무의존으로 유지하고, 렌더러 계층에 `src/ui/canvas/terrain3d.ts` 및 `src/ui/canvas/InkMap3DCanvas.tsx`를 추가한다. ① 헥스 지형과 다중 옥타브 fBm 능선 노이즈를 보간한 고해상도 연속 3D 하이트맵 메쉬(산맥 봉우리·절벽·평원·음각 하천 계곡)와 수묵 산수 버텍스 셰이딩 + 안개, ② 애니메이션 반사 수면 평면, ③ `InstancedMesh` 3D 소나무 숲, ④ 발전도(Lv1~3)별 절차적 3D 성곽·관문·개발 구획 시설, ⑤ 지형 높이에 밀착된 헥스 오버레이·ZOC·이동 범위·3D 작전선, ⑥ HD-2D 병사 군집·주장 초상화 빌보드 스프라이트·행군/돌격/화염 파티클 연출을 구현한다. 기본 렌더러는 3D 산수화이며, WebGL 실패 시 또는 상단 전환 버튼으로 기존 2D 캔버스(`InkMapCanvas.tsx`)와 즉시 전환할 수 있다.
- [x] DC-21 · RQ-20 · M-20 — **턴 조작 모델 (DC-12의 나눠 이동하기와 DC-19의 즉시 행군을 대체)**: `UnitState.moveOrigin`에 이번 턴의 이동 전 위치와 이동력을 저장한다. 값이 있으면 이동을 마친 부대이며 다시 이동할 수 없다. `undo_move`는 행동 전에만 이 값으로 되돌린다. `isUnitCommanded`(행동했거나 이동한 부대)가 참이면 `end_turn`의 자동 실행에서 제외하고 `order`는 그대로 둔다. `march_unit`은 `order`를 저장만 한다. 목표는 `attack_city`, `destroy_unit`, `enter_city`, `move_to` 네 가지다. 자동 행군은 목표에서 거꾸로 계산한 이동 비용 지도(`computeTravelCostField`)를 따라가고, 지금 자리보다 나은 칸이 없으면 움직이지 않는다. 미리보기(`previewAutoSteps`)는 상태 복사본에 실제 실행 함수를 돌려 얻는다. `moveOrigin`이 없는 옛 저장 파일은 이동 전 상태로 읽는다.
- [x] DC-22 · RQ-21 · M-21 — **세부 규칙의 기본값**: 규칙서에 없는 세부는 기준작의 방식을 기본값으로 삼고 규칙서에 근거와 함께 적는다. 사용자에게는 방향이 갈리는 선택만 묻는다. 시스템 구조만 참고하고 이름·문구·수치표·그림·소리는 직접 만든다.
- [x] DC-23 · RQ-22 · M-22 — **Unity 6 + URP**: 화면은 Unity 6과 URP로 만든다. 지형은 Unity Terrain, 병사는 GPU 인스턴싱과 거리별 간소화 모델로 그린다. 무거운 사실적 렌더링(HDRP)보다 M4에서 부드럽게 도는 쪽을 택한다.
- [x] DC-24 · RQ-21 · M-21 — **C# 규칙 엔진을 새로 작성**: TypeScript 코드를 옮기지 않고 규칙서를 기준으로 새로 쓴다. `UnityEngine`을 참조하지 않는 순수 C# 라이브러리로 두어 `dotnet test`로 시험한다. 같은 시드와 명령이면 같은 결과가 나와야 하고, 화면은 엔진이 낸 이벤트만 재생한다. 수치는 C# 코드가 아닌 데이터 파일에 둔다.
- [x] DC-25 · RQ-22 · M-22 — **화면 방향**: 사실적인 재질과 빛을 쓴다. 병사는 작고 많게 그려 부대가 군대로 보이게 하고, 피해를 입으면 대열이 줄어든다. 정보 표시는 지형을 가리지 않게 얇게 둔다. 수묵화 화풍은 웹판에만 남긴다.
- [x] DC-10 · RQ-2, RQ-22 · M-2 — **macOS 앱 (Unity 빌드로 확정)**: 앱은 Unity의 macOS 빌드로 만든다. 웹판의 Tauri 패키징은 하지 않는다.

## 미결 사항 (TBD)

- [ ] DC-9 · RQ-1 · M-1 — **정식 오리지널 타이틀 확정 (TBD)**: MVP 구현 완료 후 상표 충돌 없는 독자 한글/영문 타이틀을 확정한다(현재 코드네임 `sam11`).
- [ ] DC-11 · RQ-9 · M-9 — **효과음/BGM (TBD)**: Unity 첫 장면 뒤에 범위와 제작 방법을 정한다.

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
