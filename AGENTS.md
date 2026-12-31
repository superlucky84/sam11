# sam11 작업 원칙

- 루트 `handsoff.md`와 `docs/` 4종 문서(`REQUIREMENTS.md`, `DESIGN.md`, `IMPLEMENT.md`, `MANUAL_TEST_CHECKLIST.md`)를 먼저 읽고 작업한다. 계약 변경은 코드보다 문서에 먼저 반영한다.
- 저작권 클린 오리지널 원칙을 엄격히 지킨다. 타사 상표, 원판 바이너리, 추출 리소스, 외부 시나리오 데이터, 세이브 및 개인 경로를 커밋하지 않는다.
- 시뮬레이션 엔진(`src/core/`)은 DOM/Canvas 의존성 없이 순수 결정론적 로직으로 유지하고, 단계별 자동 테스트(`npm test`)와 문서 검사(`docatlas check docs/IMPLEMENT.md --strict`)를 통과한 뒤 커밋·푸시한다.
- 별도 코드 리뷰는 여러 단계의 변경을 모아서 진행한다. 매 단계마다 리뷰를 묻지 않는다. 기능 시험은 단계별로 진행한다.
- 실기(M4 macOS)에서 실행하지 않은 항목은 `미검증`으로 기록한다.

<!-- ctxbin-branch:start -->
After your first successful `git push` of a session to a working branch (not main/master/develop), run `npx ctxbin branch set --desc "<one-line summary>" --by antigravity` once.
<!-- ctxbin-branch:end -->
