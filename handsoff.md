# sam11 · 개발 인수인계

**v0.3 전 단계(Phase 0~13) 완료 · 2026-12-31** — M4 macOS 피드백에 이어 삼국지 11 스타일의 **전장 부대 옆 대표장수 초상화 표시**와 **출진 목표(거점 공략·부대 섬멸) 설정 → 자동 행군 & 경로상 장애물 적 부대 자동 교전** 시스템을 구현하고 11파일 53개 자동 테스트 및 실브라우저 E2E 검증을 완료했다.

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
- **Phase 8**: 정통 내정 모달(`DomesticModal.tsx`), 인사 모달(`PersonnelModal.tsx`), 출진 모달 전면 개편(`MarchModal.tsx` — 큰 초상화·능력치/적성 정렬·주장/부장 슬롯), 성장형 성곽 일러스트(`castle_lv1.jpg`, `castle_lv2.jpg`, `castle_lv3.svg`), 전 장수 수묵화 초상화(`Portrait.tsx` — 12종 AI 초상화 + 36종 문관/기병/무장 아키타입 SVG 흉상·낙관 + `onError` 폴백), `UnitPanel.tsx` 잔여 이동력 표시 및 이동 차단 반영
- **Phase 9**: `InkMapCanvas.tsx` 2.5D 사선 지형 굴곡(`Y_TILT = 0.78`, 단차 절벽·음각 하천·Painter's Algorithm·뷰포트 컬링), 광역 줌(`0.42x~2.40x`), `zoom >= 1.10` 병종별 병사 군집 LOD, `requestAnimationFrame` 경로 행군 애니메이션·흙먼지 파티클, 공격/돌격 가속 돌진·화면 흔들림·불꽃 파티클·피해 팝업·장수 수묵화 컷인 배너, 발전도별 3단계 2.5D 성곽 렌더링 구현
- **Phase 10**: `tests/core/hardening.test.ts` 보강(다인 내정 중복/정원 초과/행동완료 거부, 3단계 성곽 에셋 무결성, 저작권 클린 감사) — `npm run typecheck`, `npm test`(10파일 49테스트), `npm run build` 통과
- **Phase 11** (`ad9cdbb`): v0.2 실브라우저(`1440×900`, `vite preview`) E2E 검증 및 문서·체크리스트 동기화 완료

### v0.3 업그레이드 (Phase 12~13)
- **Phase 12**: `UnitState.order`(`attack_city` | `destroy_unit`) 및 `src/core/orders.ts` 장애물 자동 교전 엔진, `MarchModal.tsx`·`UnitPanel.tsx` 목표 설정/변경/즉시 수행 UI, `InkMapCanvas.tsx` 야전 부대 옆 주장 초상화 프레임(AI 초상화 캐시 + 수묵화 흉상 폴백)·작전선·음영 산봉우리/하천 강화
- **Phase 13**: `tests/core/orders.test.ts` 4건 추가(전체 11파일 53테스트 통과) 및 실브라우저(`174% · 병사 군집 뷰`)에서 `수춘 거점 공략` 출진·부대 옆 주장 초상화·작전선·턴 진행 종단 검증 완료

## M4 macOS 로컬 실행 / 업데이트 방법

~~~sh
cd sam11
git checkout pivot/original-hex-strategy
git pull
npm install
npm run dev
~~~

브라우저에서 표시되는 로컬 주소(기본 `http://localhost:5173`)를 열면 v0.3을 바로 플레이할 수 있다.

## 참고 사항 & 후속 후보

- **에셋 참고**: 내장 AI 이미지 생성 일일 할당량 제한으로 `castle_lv1.jpg`·`castle_lv2.jpg`와 대표 장수 12종은 AI 수묵화 래스터 이미지로, `castle_lv3.svg`와 나머지 36명은 맞춤형 수묵화 벡터 일러스트로 구성했다. 할당량 복구 후 원하면 추가 래스터 교체 가능하다.
- **미검증**: M4 macOS 실기 브라우저 실행(M-2, M-9, M-14, M-16, M-17 실기 항목)
- **TBD**: 정식 오리지널 게임 타이틀(DC-9), Tauri macOS 네이티브 앱 패키징(DC-10), Web Audio 효과음/BGM(DC-11)
- **다음 확장 후보**: Three.js 하이트맵 기반 3D 수묵 산수 지형(중국 전도 42도시, 블렌더 불필요), 외교·동맹·기교 트리, 2D 일기토/설전 미니게임

## 최신 기준 커밋

- 브랜치: `pivot/original-hex-strategy`
- v0.2 커밋: `ad9cdbb` (v0.3 Phase 12~13 마감 커밋 푸시 예정)
