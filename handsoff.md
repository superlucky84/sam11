# sam11 · 개발 인수인계

**Phase 1 완료 · 2026-12-31** — Vite + TypeScript + React + Vitest 스캐폴딩, 순수 결정론적 헥스·ZOC·경로탐색·시드 RNG 코어, 그리고 저작권 클린 오리지널 중원 6도시·4세력·48장수·30특기 DB와 단위 테스트를 완료했다.

## 완료된 작업

- **Phase 0**: 피벗 브랜치 `pivot/original-hex-strategy` 생성, 기존 `lab/` 제거, 4종 정본 문서 확정 (커밋 `977861a`)
- **Phase 1**:
  - Vite 6 + TypeScript 5.7(strict + `noUncheckedIndexedAccess`) + React 19 + Vitest 3 스캐폴딩 및 최소 `src/App.tsx` 셸 구축
  - `src/core/types.ts`: 헥스·지형·장수·특기·도시·구획·부대·화계·직렬화 가능 `GameState` 도메인 모델 정의
  - `src/core/rng.ts`: 직렬화 가능한 결정론적 `Mulberry32` PRNG
  - `src/core/hex.ts`: Pointy-top Axial ↔ odd-r 변환, 거리/이웃/링/픽셀 변환, 지형·병과·특기 이동 비용, ZOC 정지 및 ZOC→ZOC 횡이동 차단, Dijkstra 이동 범위 탐색(`computeReachableHexes`), A* 최단 경로(`findShortestPath`)
  - `src/data/`: 오리지널 특기 30종(`traits.json`), 역사 장수 48명(`officers.json`, 대표 12명 `portraitKey` 지정), 중원 32×24(768헥스)·6도시(각 12개발 구획)·2관문·4세력 시나리오(`scenario-zhongyuan.json`), 스키마 검증기(`index.ts`)
  - 검증: `npm run typecheck`, `npm test`(3파일 16테스트 통과 — 30특기 전수 커버, 6도시 간 상호 경로 연결성, `src/core/` DOM 의존성 0건, 저작권 클린 문자열 감사), `npm run build` 통과

## 다음 재개 지점

1. **Phase 2 착수**: [IMPLEMENT.md](docs/IMPLEMENT.md) 기준 내정·전투·화계·특기 30종 시뮬레이션 엔진 구현
   - `src/core/traits.ts`: 이벤트 훅 기반 오리지널 특기 30종 레지스트리
   - `src/core/domestic.ts`: 10일 턴 정산, AP, 개발 구획 건설 및 Lv1→3 흡수 합병, 모병·훈련·치안·수송
   - `src/core/combat.ts`: 5병과 상성, 주장+부장 편성, 전법(강제 이동·범위 타격·회심), 도시 공성·점령
   - `src/core/fire.ts`: 화계, 화구 설치, 풍향 확산, BFS 연쇄 폭발 및 미리보기 계산
   - `src/core/engine.ts`: 시나리오 초기 상태 생성, Command 적용, 승패 판정, JSON 저장/복원
2. Phase 2 단위 테스트(내정 합병, 5병과 전법, 화계 연쇄, 특기 30종 전수 회귀 테스트) 통과 후 Phase 3(Utility AI) 진행

## 미결 사항 (TBD) 및 블로커

- **블로커**: 없음
- **TBD**: 정식 오리지널 게임 타이틀(DC-9), Tauri macOS 패키징 시점(DC-10), Web Audio 효과음/BGM 파이프라인(DC-11)
- **미검증**: M4 macOS 실기 브라우저 실행(Phase 4 이후 검증)

## 최신 기준 커밋

- Phase 0 커밋: `977861a`
- 현재 브랜치: `pivot/original-hex-strategy` (Phase 1 커밋 및 푸시 예정)
