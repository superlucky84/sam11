# sam11 (코드네임)

원맵 헥스 턴제·내정 구획 합병·5병과 전법·화계 연쇄·이벤트 훅 기반 특기 시스템을 갖춘 **완전 오리지널 2D 수묵화 삼국 전략 게임** 프로젝트입니다.

> 이전 CrossOver + WebGL 2 화면 보정 실험 이력은 Git 히스토리(`a5196f1`)에 보존되어 있으며, 현재 저장소는 저작권 클린 오리지널 게임 MVP 개발로 피벗했습니다.

## 문서 (Doc-Driven Development)

- [인수인계 (handsoff.md)](handsoff.md)
- [요구사항 (docs/REQUIREMENTS.md)](docs/REQUIREMENTS.md)
- [설계 및 결정 기록 (docs/DESIGN.md)](docs/DESIGN.md)
- [구현 계획 (docs/IMPLEMENT.md)](docs/IMPLEMENT.md)
- [수동 검증표 (docs/MANUAL_TEST_CHECKLIST.md)](docs/MANUAL_TEST_CHECKLIST.md)

## 계획된 기술 스택 (Phase 1 착수 예정)

- `TypeScript` + `Vite` + `HTML5 Canvas (2D 수묵화)` + `React (HUD)` + `Vitest`
- `src/core/` 순수 결정론적 시뮬레이션 엔진과 `src/ui/` 100% 분리
- 추후 Tauri 기반 macOS(Apple Silicon) 네이티브 앱 패키징 지원 예정

## 문서 검증

~~~sh
npx docatlas@0.11.0 check docs/IMPLEMENT.md --strict
~~~

[DocAtlas 스킬 라이선스](DOCATLAS-LICENSE.txt) · [ctxbin 스킬 라이선스](CTXBIN-LICENSE.txt)
