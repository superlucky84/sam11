# sam11 · 개발 인수인계

**v0.5 완료 · 2027-01-01** — 턴 조작을 "직접 명령 먼저, [진행]하면 나머지는 목표대로 자동"으로 바꿨다(Phase 16~17, 12파일 65개 자동 시험 통과). Unity 6 전환과 Steam 출시 목표, 차별화 시스템을 확정하고 규칙의 정본인 [규칙서](docs/RULES.md)에 적었다. 차별화 시스템은 아직 문서에만 있고 코드에는 없다.

## 결정된 방향

- 핵심은 **"장수의 성격을 읽고 속이는 삼국지"**다: 장수의 기질, 안개와 속임수, 변하는 땅 (규칙서 9·10·12장).
- 부장을 잠시 떼어 보내는 장수 작전과 그 자리에서 끝나는 외교를 더한다 (규칙서 11·13장).
- 전법, 시설, 기교, 불은 기준작과 다르게 바꾼다 (규칙서에서 웹판이 "옛 방식"인 항목).
- 화면은 사실적인 분위기에 작고 많은 병사다. 직접 명령이 먼저이고 [진행]하면 나머지가 움직이는 조작은 유지한다.
- 말하지 않은 세부는 기준작 방식을 따르고 사용자에게 하나씩 묻지 않는다.

## 다음 재개 지점

작업 환경을 클라우드에서 사용자의 M4 Mac으로 옮긴다.

1. **Phase 18 (웹판에서 장수의 기질 시험)**: 바로 시작할 수 있다. 관련 코드는 `src/core/orders.ts`의 `executeUnitOrder`와 `previewAutoSteps`, 데이터는 `src/data/officers.json`이다.
2. **Phase 19 (Unity 첫 장면)**: Mac에 Unity 6이 있어야 한다. Phase 18과 나란히 진행할 수 있다.
3. **Phase 20 (C# 규칙 엔진 1)**: 기질을 시험한 뒤 시작한다. 그 전에 규칙서 1~3장의 "대조 필요" 항목을 확인한다.

### Mac에 필요한 것

| 도구 | 언제 | 비고 |
|---|---|---|
| Node.js 22 | 지금 | 웹판 실행과 시험 |
| Unity Hub와 Unity 6 | Phase 19 전 | macOS(Apple Silicon)용, Mac Build Support 포함 |
| .NET SDK 8 이상 | Phase 20 전 | 규칙 엔진 시험용 |

웹판에서 알려진 약점(새 엔진에서 해결): 초반에 복양이 2턴 만에 함락되고 조조군이 지나치게 자주 이긴다. 충성도의 쓰임, 포로, 도시 병사의 병량 소비, 관문의 소유가 없다.

## 완료된 작업

### MVP v0.1 (Phase 0~6)
- **Phase 0** (`977861a`): 피벗 초기화, 기존 `lab/` 제거, Doc-Driven 4종 문서 확정
- **Phase 1** (`270cf6b`): Vite/TS/React/Vitest 스캐폴딩, Axial 헥스·ZOC·A*·Mulberry32 RNG, 오리지널 중원 32×24·6도시·2관문·4세력·48장수·30특기 DB
- **Phase 2** (`f972f87`): 10일 턴제·AP·인접 구획 흡수 합병(Lv1→3), 5병과·8종 전법·공성/점령, 화계 및 화구 BFS 연쇄 폭발, 특기 30종 훅 레지스트리, JSON 저장/복원
- **Phase 3** (`a67d849`): 3단계 계층형 Utility AI 및 5시드 × 50턴 헤드리스 시뮬레이션
- **Phase 4** (`474f1aa`): DPR 대응 2D 수묵화 Canvas 맵 렌더러, ZOC/전투/화계 연쇄 실시간 미리보기 HUD, AI 수묵화 초상화 12종 + 한지 텍스처
- **Phase 5** (`7a8295a`): 경계 조건 회귀 테스트 + 저작권 클린 감사 및 에셋 무결성 검증
- **Phase 6** (`f08e63a`): v0.1 실브라우저 E2E 통합 검증 및 `favicon.ico` SVG 낙관 반영

### v0.2 업그레이드 (Phase 7~11)
- **Phase 7** (`07fcde7`): `UnitState.remainingMove` 턴당 이동력 소진·ZOC 정지, `CommandVisualEvent`, 다인(1~3명) 내정 및 `previewDomesticAction`, 인사 명령 3종(`transfer_officer`, `reward_officer`, `search_city`), `getCityDevelopmentTier` 및 `tests/core/v02-core.test.ts` 구현
- **Phase 8~11** (`ad9cdbb`): 정통 다인 내정/인사/출진 모달 전면 개편, 2.5D 지형/LOD/행군·돌격 연출, 성장형 3단계 성곽, 48명 전 장수 초상화 노출 및 실브라우저 E2E 완료

### v0.3 업그레이드 (Phase 12~13)
- **Phase 12~13** (`05ddfb1`): `UnitState.order`(`attack_city` | `destroy_unit`) 및 `src/core/orders.ts` 장애물 자동 교전 엔진, 출진/부대 패널 목표 UI, 지도 위 부대 옆 주장 초상화 프레임·작전선 및 53개 자동 테스트·E2E 완료

### v0.4 업그레이드 (Phase 14~15, `c2be6cb`)
- **Phase 14**: `three`/`@types/three` 설치, `src/ui/canvas/terrain3d.ts`(연속 3D fBm 산맥·계곡·하천 하이트맵, GLSL 물결 셰이더, `InstancedMesh` 3D 소나무 숲, Lv1~3 3D 성곽·관문·구획 시설, 3D 병사 군집·주장 초상화 빌보드), `src/ui/canvas/InkMap3DCanvas.tsx`(팬/줌/회전 3D 카메라, 레이캐스팅 헥스 피킹, 3D 작전선, 행군/돌격/화염 이펙트), `App.tsx` 기본 3D + `3D↔2D` 전환 및 WebGL 자동 폴백 구현
- **Phase 15**: 전체 11파일 53테스트 통과(`src/core/` DOM/Three.js 무의존성 유지) 및 실브라우저(`1440×900`) WebGL 3D E2E 검증 완료

### v0.5 업그레이드 (Phase 16~17)
- **Phase 16~17**: `moveOrigin`·`undo_move`로 턴당 이동 한 번과 이동 취소, 출진 즉시 행군 제거, [진행] 때 미명령 부대만 자동 진행, 입성·칸 이동 목표, 여러 턴 이동 비용 기준 길 찾기, 멈출 칸 미리보기, 상단 부대 집계 버튼

## M4 macOS 로컬 실행 / 업데이트 방법

~~~sh
cd sam11
git checkout pivot/original-hex-strategy
git pull
npm install
npm run dev
~~~

> `three` 패키지가 추가되었으므로 반드시 `npm install`을 한 번 실행한 뒤 `npm run dev`를 실행하세요.

## 참고 사항 & 후속 후보

- **조작 팁 (3D 수묵 산수 모드)**: 좌클릭 드래그 = 이동(팬), **우클릭 드래그 또는 `Q`/`E` 키** = 3D 카메라 회전, 마우스 휠 = 확대/축소(확대할수록 시점이 낮아지며 입체 산맥과 병사 군집이 강조됨), 상단 `격자 ON/OFF` · `2D 평면 전환` 버튼 지원
- **에셋 참고**: 내장 AI 이미지 생성 일일 할당량 제한으로 `castle_lv1.jpg`·`castle_lv2.jpg`와 대표 장수 12종은 AI 수묵화 래스터 이미지로, `castle_lv3.svg`와 나머지 36명은 맞춤형 수묵화 벡터 일러스트로 구성했다.
- **미검증**: M4 macOS 실기 브라우저 실행(M-2, M-9, M-14, M-16, M-17, M-19, M-20 실기 항목)
- **TBD**: 정식 오리지널 게임 타이틀(DC-9), 효과음/BGM(DC-11)
