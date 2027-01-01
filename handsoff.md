# sam11 · 개발 인수인계

**v0.2 전 단계(Phase 0~11) 완료 · 2026-12-31** — M4 macOS 실기 플레이테스트 피드백을 반영해 잔여 이동력 강제, 정통 다인 내정·인사·출진 UX 전면 개편, 2.5D 지형 굴곡·줌 LOD 병사 군집·이동/돌격 애니메이션·3단계 성장형 성곽 렌더링을 모두 구현하고, 10파일 49개 자동 테스트 및 실브라우저 E2E 통합 검증을 완료했다.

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
- **Phase 11**: 실브라우저(`1440×900`, `vite preview`) E2E 검증(`진류` SVG 초상화, 내정 1~2인 실시간 비교 및 실행, 인사 탐색, 출진 슬롯/정렬, `잔여 이동력 24/24`, AI 턴 진행, `143% · 병사 군집 뷰` LOD 및 2.5D 성곽) 및 문서·체크리스트 동기화 완료

## M4 macOS 로컬 실행 / 업데이트 방법

~~~sh
cd sam11
git checkout pivot/original-hex-strategy
git pull
npm install
npm run dev
~~~

브라우저에서 표시되는 로컬 주소(기본 `http://localhost:5173`)를 열면 v0.2를 바로 플레이할 수 있다.

## 참고 사항 & v0.3 후속 후보

- **에셋 참고**: 내장 AI 이미지 생성 일일 할당량 제한으로 `castle_lv1.jpg`·`castle_lv2.jpg`와 대표 장수 12종은 AI 수묵화 래스터 이미지로, `castle_lv3.svg`와 나머지 36명은 맞춤형 수묵화 벡터 일러스트로 구성했다. 할당량 복구 후 원하면 추가 래스터 교체 가능하다.
- **미검증**: M4 macOS 실기 브라우저 실행(M-2, M-9, M-14, M-16 실기 항목)
- **TBD**: 정식 오리지널 게임 타이틀(DC-9), Tauri macOS 네이티브 앱 패키징(DC-10), Web Audio 효과음/BGM(DC-11)
- **v0.3 추천 확장**: 중국 전역 대형 헥스 맵(42도시·4,000+ 헥스, 이미 구현된 뷰포트 컬링 활용), 외교·동맹·기교 트리, 2D 일기토/설전 미니게임, 추가 장수 AI 초상화 교체

## 최신 기준 커밋

- 브랜치: `pivot/original-hex-strategy`
- Phase 7 커밋: `07fcde7` (Phase 8~11 통합 마감 커밋 푸시 예정)
