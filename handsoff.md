# sam11 · 개발 인수인계

**Phase 2 완료 · 2026-12-31** — 내정 구획 흡수 합병(Lv1→3), 5병과 전투·전법·공성·점령, 화계 및 화구 BFS 연쇄 폭발, 이벤트 훅 기반 오리지널 특기 30종, 마스터 엔진·저장/복원 직렬화와 34개 자동 회귀 테스트를 완료했다.

## 완료된 작업

- **Phase 0**: 피벗 브랜치 `pivot/original-hex-strategy` 생성, 기존 `lab/` 제거, 4종 정본 문서 확정 (커밋 `977861a`)
- **Phase 1**: Vite/TS/React/Vitest 스캐폴딩, 헥스·ZOC·A*·Mulberry32 RNG, 오리지널 중원 32×24·6도시·4세력·48장수·30특기 DB 구축 (커밋 `270cf6b`)
- **Phase 2**:
  - `src/core/traits.ts`: 8종 이벤트 훅 기반 오리지널 특기 30종 전수 레지스트리
  - `src/core/domestic.ts`: 10일(순) 턴 정산, AP 회복/차감, 구획 건설 및 인접 동일 시설 흡수 합병(Lv1→2→3), 모병·훈련·치안·수송, 부대 병량 소모·탈영
  - `src/core/fire.ts`: 화구/업화구 설치, 풍향 확산, BFS 연쇄 폭발 및 UI·실행 공용 `previewFireChain`
  - `src/core/combat.ts`: 5병과 상성, 주장+부장 2명 편성(최고 능력치·최고 적성·특기 합산), 8종 병과 전법(강제 이동·횡소·관통·화시 등), 혼란 계략, 공성/도시 점령/세력 멸망
  - `src/core/engine.ts`: 시나리오 초기 상태, 불변 스타일 `dispatchCommand`, 턴/달력/풍향 진행, 천하통일 판정, JSON 저장/복원 검증
  - 검증: `npm run typecheck`, `npm test`(7파일 34테스트 통과 — 특기 30종 전수, 내정 합병, 5병과 전법, 화계 1:1 미리보기 일치, 공성 점령, 저장/복원, `src/core/` DOM 의존성 0건), `npm run build` 통과

## 다음 재개 지점

1. **Phase 3 착수**: [IMPLEMENT.md](docs/IMPLEMENT.md) 기준 계층형 Utility AI (`src/core/ai.ts`) 구현
   - 세력 전략(공격/방어/내정 우선 도시 선정) → 도시 내정·합병·모병·출진 → 부대 전술(이동·전법·화계·집중 공격·공성·퇴각)
   - 다중 시드(최소 5개 시드) AI vs AI 50턴 헤드리스 시뮬레이션 테스트(`tests/core/ai.test.ts`) 통과
2. 이후 Phase 4(2D 수묵화 Canvas UI, QoL 미리보기, 대표 장수 AI 수묵화 초상화 8~12장 생성) → Phase 5(Test Hardening) → Phase 6(Integration Test) 진행

## 미결 사항 (TBD) 및 블로커

- **블로커**: 없음
- **TBD**: 정식 오리지널 게임 타이틀(DC-9), Tauri macOS 패키징 시점(DC-10), Web Audio 효과음/BGM 파이프라인(DC-11)
- **미검증**: M4 macOS 실기 브라우저 실행(Phase 4 이후 검증)

## 최신 기준 커밋

- Phase 1 커밋: `270cf6b`
- 현재 브랜치: `pivot/original-hex-strategy` (Phase 2 커밋 및 푸시 예정)
