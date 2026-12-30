# 설계와 결정 기록

## 확정 사항

- [x] DC-1 · RQ-5 · M-7 — 사용자 선택에 따라 GitHub에 코드와 문서를 두고 ctxbin에 커밋과 인수인계를 저장한다. package.json에는 name만 둔다. 폴더를 바꿔도 같은 브랜치에서 동일한 키를 쓴다.
- [x] DC-2 · RQ-2 · M-1, M-3 — 원본과 개인 백업을 분리한다. 새 환경에서 시험 저장으로 실제 저장 위치를 먼저 찾는다. 기존 파일과 충돌하면 복사를 중지하고 빈 테스트 환경에서 다시 시도한다.
- [x] DC-3 · RQ-3 · M-4, M-5 — 사용자가 고른 최대 개선 방향을 따른다. 같은 장면에서 한 번에 한 가지 효과만 변경해 보정 이득과 비용을 비교한다.

## 실험 순서와 미결 사항

- [ ] DC-4 · RQ-1 · M-2 — 실행 환경 TBD. [CrossOver](https://support.codeweavers.com/en_US/user-guides/crossover-mac-user-guide)의 새 전용 보틀과 기본 그래픽 설정으로 시작한다. 정상 설치와 인증, 영상, 한글, 새 게임을 확인한다. 실패하면 오류와 재현 절차를 남기고 보유한 정식 호환 판본이나 Windows 원격 플레이 가능성을 평가한다.
- [ ] DC-5 · RQ-3 · M-4 — 출력 방식 TBD. 게임이 제공하는 해상도별 실제 렌더링 크기와 macOS 표시 크기를 구분한다. [고해상도 모드](https://support.codeweavers.com/en_US/advanced-settings-in-crossover-mac-26)는 별도 실험한다. 글자가 너무 작아지거나 입력이 어긋나면 이전 설정으로 되돌린다.
- [ ] DC-6 · RQ-3, RQ-4 · M-5, M-6 — 후처리 방식 TBD. 설정만으로 부족하면 [ScreenCaptureKit](https://developer.apple.com/documentation/screencapturekit/sccontentfilter)으로 선택한 창만 받아 Metal에서 처리하는 시제품을 평가한다. 다른 앱, 오디오, 디스크 녹화는 제외한다. 권한 거부나 창 소실 시 표시를 중단한다.

후처리 후보 순서는 원본 크기 확인 → 필요할 때만 비율 유지 확대 → 가장자리 완화 → 약한 선명도 → 색 조정이다. 입력을 가로채지 않으며 원본 비교와 즉시 종료 수단을 제공한다. 지도 이동 중 깜빡임, 인물 윤곽의 밝은 테두리, 한글 획 손실이 생긴 단계는 기본값에서 제외한다.
