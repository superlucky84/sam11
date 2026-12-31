# 구현 계획

## 인수인계

현재 상태와 다음 시험은 [handsoff.md](../handsoff.md)에서 확인한다.

## Phase 0A — Windows 공통 화질 실험 (완료)

Refs: RQ-3, RQ-6, DC-3, DC-7, M-8

진입 조건은 Windows와 WebGL 2 브라우저다. 기준 시험은 모든 보정을 끈 합성 화면이다.

- [x] 외부 의존성 없이 열리는 비교 도구와 공통 셰이더를 만든다.
- [x] 로컬 이미지, 중립 설정, 확대 크기, 보정 결과 저장을 검사한다.

종료 조건은 Windows에서 M-8 통과다. Mac 시험 결과는 별도로 남긴다.

Windows Chrome 159에서 합성 화면과 테스트 PNG로 M-8을 확인했다. Edge는 자동 실행 중 종료되어 미검증이다. 아래 목록에는 같은 변경에 포함된 Phase 0B 시제품도 포함한다.

Files:
- `AGENTS.md` (modified)
- `README.md` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `handsoff.md` (modified)
- `lab/app.js` (added)
- `lab/index.html` (added)
- `lab/render.js` (added)
- `lab/style.css` (added)
- `tests/lab.cjs` (added)

## Phase 0B — 실제 창 검증과 이전 판단

Refs: RQ-3, RQ-7, RQ-8, DC-8, DC-9, DC-10, M-8, M-9, M-10

진입 조건은 공통 셰이더 준비다. 기준 시험은 합성 영상 입력과 캡처 거부다.

- [x] 창 선택과 중지, 외부 종료, 잘못된 대상 거부를 구현하고 시험한다.
- [x] 실제 게임의 정지 화면을 비교하고 밝고 어두운 획의 포화 방지와 256단계 회귀 시험을 추가했다.
- [x] Windows Chrome에서 실제 게임 메뉴와 지도 전환을 확인했다. 1배 비교와 2배 전체 보정을 시험했다.
- [ ] 보류 · Windows에서 반복 이동과 두 가지 공유 종료 절차를 검증하지 못했다.

Windows 단계는 부분 검증 상태로 보류한다. 이후 개발과 M-9는 M4에서 진행한다. Windows 재접속은 Phase 1의 전제 조건이 아니다.

## Phase 1 — M4 실행 기준 확보

Refs: RQ-1, RQ-5, RQ-6, RQ-8, DC-1, DC-4, DC-7, DC-9, M-2, M-7, M-8, M-9, M-10

M4와 저장소가 있으면 진입한다. 기준 시험은 합성 화면에서 모든 보정을 끈 상태다. 게임 실기 단계에서만 정식 설치 수단이 필요하다.

- [ ] 저장소를 복제해 M-7, M-8, M-10을 확인하고 macOS, 칩, 화면 배율과 Chrome 버전을 기록한다. 게임 설치 후 M-2와 M-9를 진행한다.
- [ ] 새 게임 진입부터 한 턴 진행까지 확인하고 실행 경로를 확정한다.

종료 조건은 재실행 시에도 M-2, M-7, M-8, M-9가 통과하는 것이다.

## Phase 2 — 세이브 이전

Refs: RQ-2, DC-2, M-1, M-3

진입 조건은 Phase 1 통과다. 기준 시험은 빈 환경의 시험 슬롯 저장과 재로드다.

- [ ] 백업의 무결성을 확인하고 복제 환경에만 가져온다.
- [ ] 이전 슬롯에서 진행한 뒤 비어 있는 슬롯에 저장한다.

종료 조건은 원본 보존과 재시작 후 새 슬롯 로드다.

## Phase 3 — 화면 개선

Refs: RQ-3, RQ-4, DC-3, DC-5, DC-6, M-4, M-5, M-6

진입 조건은 재현 가능한 세이브 확보다. 기준 시험은 보정 전 고정 장면과 지도 이동이다.

- [ ] 해상도와 배율 조합을 먼저 비교한다.
- [ ] 필요 시 보정 도구를 구현하고 단계별 켜기와 끄기를 비교한다.

종료 조건은 선택한 설정의 개선 근거와 복귀 절차를 기록하고 M-4부터 M-6까지 통과하는 것이다.

## Phase 4 — Test Hardening

Refs: RQ-2, RQ-4, DC-2, DC-6, M-3, M-6

진입 조건은 실행 설정 후보 확정이다. 기준 시험은 정상 종료 후 재실행이다.

- [ ] 파일 충돌과 권한 거부를 재현한다. 창 이동, 최소화, 화면 전환과 강제 종료를 시험한다.

종료 조건은 원본 변경, 잔류 창, 입력 차단이 없는 것이다.

## Phase 5 — Integration Test

Refs: RQ-1, RQ-2, RQ-3, RQ-4, RQ-5, DC-1, DC-2, DC-3, DC-4, DC-5, DC-6, M-1, M-2, M-3, M-4, M-5, M-6, M-7, M-8, M-9, M-10, RQ-6, RQ-7, RQ-8, DC-7, DC-8, DC-9

진입 조건은 결함 수정 완료다. 기준 시험은 새 복제본에서 README를 따르는 것이다.

- [ ] 복원, 실행, 플레이, 저장, 재실행, 보정 해제를 순서대로 확인한다.

종료 조건은 모든 수동 검증 통과와 버전별 제한 사항 기록이다.
