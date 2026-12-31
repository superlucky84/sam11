# sam11 · 개발 인수인계

**Phase 0 완료 · 2026-12-31** — 기존 CrossOver/WebGL 화면 보정 접근(이전 커밋 `a5196f1`)을 종료하고, **완전 오리지널 2D 수묵화 헥스 삼국 전략 게임**으로 프로젝트를 피벗했다. 기존 `lab/` 및 `tests/lab.cjs`를 정리하고 4종 정본 문서([REQUIREMENTS.md](docs/REQUIREMENTS.md), [DESIGN.md](docs/DESIGN.md), [IMPLEMENT.md](docs/IMPLEMENT.md), [MANUAL_TEST_CHECKLIST.md](docs/MANUAL_TEST_CHECKLIST.md))를 Doc-Driven 기준으로 확정했다.

## 완료된 작업

- 피벗 브랜치 `pivot/original-hex-strategy` 생성 및 기존 실험 코드(`lab/`, `tests/lab.cjs`) 제거
- 저작권 클린 오리지널 원칙(RQ-1, DC-1) 및 상업 확장 가능 구조 확정
- MVP 1차 스코프 확정:
  - 기술 스택: `TypeScript + Vite + HTML5 Canvas(2D 수묵화) + React HUD + Vitest` (`src/core/` 100% 분리)
  - 전장/DB: 중원 32×24 헥스 맵, 6도시(허창·진류·복양·소패·수춘·여남), 4세력(조조·유비·여포·원술), 오리지널 역사 장수 40~50명
  - 핵심 시스템: 10일(순) 턴제·AP·내정 구획 흡수 합병(Lv1→3), 5병과·주장/부장 편성·ZOC·전법·공성, 화계 및 화구 연쇄 폭발(풍향 포함), 이벤트 훅 기반 오리지널 특기 30종, 3단계 Utility AI
  - 비주얼/QoL: 이동·ZOC·예상 피해·화계 연쇄 실시간 미리보기, 쾌속 AI 턴, 대표 장수 8~12명 AI 수묵화 초상화 + 한지 텍스처 + 낙관 폴백
- Phase 0~6(Test Hardening 및 Integration Test 포함) 구현 계획과 M-1~M-10 수동 검증표 작성

## 다음 재개 지점 (내일 10시 토큰 리셋 후 바로 시작)

1. **Phase 1 착수**: `pivot/original-hex-strategy` 브랜치에서 `Vite + TypeScript + React + Vitest` 스캐폴딩 생성
2. `src/core/types.ts`, `hex.ts`, `rng.ts` 구현 및 단위 테스트 작성
3. `src/data/` 오리지널 중원 6도시 맵·4세력·역사 장수 40~50명·특기 30종 JSON DB 작성 및 스키마 검증 테스트 통과
4. 이후 [IMPLEMENT.md](docs/IMPLEMENT.md) 순서대로 Phase 2(엔진) → Phase 3(AI) → Phase 4(2D 수묵화 UI + AI 초상화 생성) → Phase 5(Test Hardening) → Phase 6(Integration Test) 진행

## 미결 사항 (TBD) 및 블로커

- **블로커**: 없음 (사용자 토큰 리셋 대기 후 Phase 1 바로 착수 가능)
- **TBD**: 정식 오리지널 게임 타이틀(DC-9), Tauri macOS 패키징 시점(DC-10), Web Audio 효과음/BGM 파이프라인(DC-11)

## 최신 기준 커밋

- 피벗 직전 마지막 구버전 커밋: `a5196f1` (기존 CrossOver/WebGL 실험 이력은 Git 히스토리에 보존)
- 현재 브랜치: `pivot/original-hex-strategy` (Phase 0 문서 피벗 커밋 예정)
