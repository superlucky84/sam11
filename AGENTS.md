# sam11 작업 원칙

- 루트 `handsoff.md`와 `docs/` 4종 문서(`REQUIREMENTS.md`, `DESIGN.md`, `IMPLEMENT.md`, `MANUAL_TEST_CHECKLIST.md`)를 먼저 읽고 작업한다. 계약 변경은 코드보다 문서에 먼저 반영한다.
- 게임 규칙의 정본은 `docs/RULES.md`다. 여기에 없는 세부 동작은 기준작(사용자가 지정한 같은 장르 고전의 확장판)의 방식을 기본값으로 삼고, 근거와 함께 규칙서에 적는다. 사용자에게 하나씩 묻지 않고, 게임의 방향이 갈리는 선택만 묻는다.
- 이 게임만의 시스템(규칙서 9~13장과 DC-26에서 바꾸기로 한 항목)은 기준작 방식보다 우선한다. Steam 출시작이므로 기준작을 그대로 옮기지 않는다.
- 저작권 클린 오리지널 원칙을 엄격히 지킨다. 타사 상표, 원판 바이너리, 추출 리소스, 외부 시나리오 데이터, 세이브 및 개인 경로를 커밋하지 않는다.
- 시뮬레이션 엔진(`unity/Packages/com.sam11.core`)은 `UnityEngine` 의존성 없이 순수 결정론적 C# 로직으로 유지하고, 단계별 자동 테스트(`core-tests/run.sh`)와 문서 검사(`docatlas check docs/IMPLEMENT.md --strict`)를 통과한 뒤 커밋·푸시한다.
- 별도 코드 리뷰는 여러 단계의 변경을 모아서 진행한다. 매 단계마다 리뷰를 묻지 않는다. 기능 시험은 단계별로 진행한다.
- 실기(M4 macOS)에서 실행하지 않은 항목은 `미검증`으로 기록한다.

<!-- ctxbin-branch:start -->
After your first successful `git push` of a session to a working branch (not main/master/develop), run `npx ctxbin branch set --desc "<one-line summary>" --by antigravity` once.
<!-- ctxbin-branch:end -->
