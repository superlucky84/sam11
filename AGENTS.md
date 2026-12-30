# sam11 작업 원칙

- 루트 handsoff.md를 먼저 읽고 요구사항과 설계를 확인한다. 계약 변경은 문서에 먼저 반영한다.
- 작업 단위별로 검증 결과를 남기고 커밋한 뒤 origin에 푸시한다. 게임, 세이브, 패치, 인증 정보, 개인 경로와 플레이 화면은 커밋하지 않는다.
- 별도 코드 리뷰는 여러 단계의 변경을 모아서 진행한다. 매 단계마다 리뷰를 묻지 않는다. 기능 시험은 단계별로 진행한다.
- M4에서 실행하지 않은 항목은 미검증으로 기록한다.

<!-- ctxbin-branch:start -->
After your first successful `git push` of a session to a working branch (not main/master/develop), run `npx ctxbin branch set --desc "<one-line summary>" --by codex` once.
<!-- ctxbin-branch:end -->
