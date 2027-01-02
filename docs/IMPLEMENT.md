# 구현 계획

앞으로 할 일만 적는다. 단계는 만든 차례가 아니라 **주제**로 나눈다.

## 인수인계

현재 상태, 완료 항목, 다음 재개 지점은 [handsoff.md](../handsoff.md)에서 확인한다.

## 끝난 단계

| 단계 | 내용 | 기록 |
|---|---|---|
| Phase 0~18-1 | 브라우저에서 만든 웹판 (동결) | [history/web.md](history/web.md), 그때의 요구사항과 설계는 [history/web-contract.md](history/web-contract.md) |
| Phase 19~20 | Unity 기반, 첫 전투, 전국 지도, 나라 살림, 길목의 싸움(성의 사격, 관문, 항구와 배, 화살탑과 쇠사슬) | [history/unity-first-battle.md](history/unity-first-battle.md) |

## 문서를 쓰는 법

- 한 단계는 주제 하나를 다루고, 작은 단계(`Phase 21-1`)로 나눠 하나씩 커밋한다. 작은 단계가 끝나면 그 단계 아래에 결과와 `Files:`를 적는다.
- 단계를 닫으면 내용을 `docs/history/`로 옮기고 위의 표에 한 줄만 남긴다. 보관한 기록은 고치지 않는다.
- 규칙서는 아직 한 파일로 둔다. Phase 22에서 도시를 빼앗고 부대를 내보내게 되면 전투, 나라 살림, 지도와 인물의 세 파일로 나눈다. 규칙 번호(RL)는 그대로 쓴다.
- 규칙서의 "대조 필요" 항목은 그 규칙을 만들기 전에 대조한다.
- 검사는 `docatlas check docs/IMPLEMENT.md docs/history/*.md --strict`로 한다.

## Phase 21 — 공성: 병기와 성벽 (진행 중)

Refs: RQ-38, DC-48, DC-50, DC-51, DC-52, M-43, M-45, M-46, M-47

진입 조건은 Phase 20 완료다. 길목의 싸움(RQ-38)에서 남은 성벽 쪽을 마친다.

- [x] Phase 21-1: 충차와 정란을 만들고, 수도의 두꺼운 성벽을 병기로 무너뜨리는 낙양 전장을 만든다(RL-404, RL-409, RL-420~423).
- [ ] Phase 21-2: 막힌 관문을 돌아가는 숨은 산길을 만든다. 규칙서 16장의 후보를 먼저 규칙으로 옮긴다.

종료 조건은 큰 성을 사람 손으로 칠 때와 병기로 칠 때의 차이가 뚜렷하고, 지키는 쪽과 치는 쪽의 승률이 크게 기울지 않는 것이다.

### Phase 21-1 결과 (2027-01-02)

- **충차와 정란**: 병과 둘을 더했다. 충차는 성벽에 붙어 크게 깎고, 정란은 세 칸 떨어져 수비병을 쏜다. 둘 다 무력 대신 지력을 쓰고, 숲·여울·산·강에 못 가며, 흘려 물러나지 못하고 전법이 없다. 부대 카드에 쓰임과 못 가는 땅을 적었다. AI는 충차로 성벽을, 정란으로 수비병을 치고, 정란은 성의 화살이 닿지 않는 세 칸 자리를 먼저 고른다.
- **낙양 공방**: 두꺼운 성벽(RL-117)의 수도를 조조군으로 지키거나 원술군으로 친다. 전국 지도에서 낙양을 눌러 시작한다. 낙양은 내 도시라 상대 도시의 카드에만 있던 전투 단추를 내 도시의 카드에도 넣었다.
- **모습**: 병사들이 병기 두 대를 에워싸고 민다. 바퀴는 간 거리만큼 구르고, 충차의 통나무는 흔들려 성벽을 치며, 정란은 마루에 오른 병사가 쏜다. 병력이 반으로 줄면 한 대가 기울며 무너지고 나머지가 가운데로 모인다.
- **낙양의 승률** (300판, 조조군/원술군): AI끼리 54/46, 조조군을 지휘하면 59/41, 원술군을 지휘하면 55/45, 가운데 11~12턴. 함락 139번 가운데 59번은 성벽이 무너져서다. 병기를 같은 병력의 창병과 노병으로 바꾸면 원술군의 승률이 61%에서 7%로 떨어졌다(병력을 마지막으로 맞추기 전의 값). 조조군이 대응 하나만 고집하면 맞받아치기 86%, 굳게 지키기 20%, 흘려 물러나기 34%다. 복양 38/62, 호로관 48/52, 연진 58/42는 그대로다.
- **전국 지도**: 전장의 산이 바깥 여백까지 이어져 황하를 끊던 것을, 전장의 칸 밖을 지나는 강을 전장의 땅에도 파서 고쳤다(`Continent.Passing`, `Ground.Stream`). 호로관 옆의 황하도 함께 이어졌다.
- **남은 것**: 낙수는 전장에만 있고 전국 지도의 강에는 없어, 전장의 양쪽 산골짜기에서 시작하고 끝난다. 전국 지도에 넣으면 낙양 둘레의 땅과 맹진의 자리가 바뀌어 시험 넷이 깨지므로 미뤘다.
- **속도** (M4, 2880×1790, 담채): 낙양은 보는 거리에 따라 평균 44~56, 같은 때 잰 호로관은 46~56, 복양은 43~49 FPS.
- **확인**: 명령줄 시험 157개, Unity 시험 222개 통과. M4 앱에서 충차가 성벽을 치는 것, 정란의 사격, 조조군의 공격으로 충차 한 대가 무너지는 것, 부대 카드와 도시 카드, 전국 지도를 보았다. 병기를 지키고 부수는 재미와 난이도는 사용자가 볼 것(M-47).

Files:
- `art/build.py` (modified)
- `art/engine.py` (added)
- `core-tests/Balance.cs` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Models/engine_belfry.fbx` (added)
- `unity/Assets/Art/Resources/Models/engine_belfry_axle.fbx` (added)
- `unity/Assets/Art/Resources/Models/engine_ram.fbx` (added)
- `unity/Assets/Art/Resources/Models/engine_ram_axle.fbx` (added)
- `unity/Assets/Art/Resources/Models/engine_ram_log.fbx` (added)
- `unity/Assets/Art/Resources/Shaders/Building.shader` (modified)
- `unity/Assets/Scripts/Tests/Sam11.View.Tests.asmdef` (modified)
- `unity/Assets/Scripts/Tests/SiegeEngineTests.cs` (added)
- `unity/Assets/Scripts/View/Atlas.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/Battles.cs` (modified)
- `unity/Assets/Scripts/View/CityDesk.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/Continent.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Ground.cs` (modified)
- `unity/Assets/Scripts/View/SiegeEngine.cs` (added)
- `unity/Assets/Scripts/View/Troops.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-luoyang.json` (added)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Engines.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/HexMap.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Movement.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/EngineTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/TestBattle.cs` (modified)

## Phase 22 — 나라 살림과 전쟁 잇기 (예정)

Refs: RQ-21, RQ-25, RQ-36, RQ-38, RQ-40, RQ-41, RQ-42, RQ-46, DC-22, DC-24, DC-27, DC-44, M-21, M-36, M-49, M-50

진입 조건은 Phase 21 완료와 규칙서 4~6장 대조 완료다. 지금은 모은 병사와 무기가 쌓이기만 하고, 이긴 뒤에도 도시를 얻지 못한다.

- [ ] 성에서 병사와 무기로 부대를 꾸려 내보내고, 전국 지도에서 싸움으로 이어지게 한다. 꾸리는 화면에서 얼굴, 능력, 적성, 부대의 세기를 견준다. 병사 훈련을 둘지(RL-205)와 성이 커지는 모습을 둘지 여기서 정한다.
- [ ] 빼앗은 도시의 땅과 시설, 살림을 이어받는다. 도시, 관문, 항구의 주인이 바뀐다.
- [ ] 다른 나라도 살림을 하고 쳐들어온다. 본 정보만으로 거점을 지키고 공격한다.
- [ ] 도시 사이의 수송과 먼 도시를 군단으로 묶어 맡기기(RL-605)의 범위를 정하고 만든다.
- [ ] 저장하고 이어 하기. 저장과 복원, 같은 시드와 명령의 결과가 같은지 시험한다.
- [ ] 규칙서를 세 파일로 나눈다.
- [ ] 사용자가 전투를 해 본 뒤 웹판 코드와 웹판용 도구 설정을 저장소에서 지운다.

종료 조건은 도시 하나에서 시작해 병사를 모으고, 이웃 도시를 빼앗아 살림을 잇는 것이다.

## Phase 23 — 지형과 불, 계략 (예정)

Refs: RQ-25, RQ-27, RQ-45, DC-27, DC-30, M-25, M-27, M-53

진입 조건은 Phase 21 완료다. Phase 22와 순서를 바꿔도 된다.

- [ ] 지형이 만드는 전법과 계략, 불을 데이터 파일 기반으로 만든다. 불이 생기면 쇠사슬과 배, 병기가 탄다(RL-419).
- [ ] 둑, 언 강, 진창, 불탄 숲을 칸의 상태로 만든다.
- [ ] 안개와, 장수를 보내지 않는 속임수를 만든다.

종료 조건은 같은 전장이라도 날씨와 땅에 따라 다른 작전이 통하는 것이다.

## Phase 24 — 장수: 진화, 인사, 작전, 외교 (예정)

Refs: RQ-26, RQ-28, RQ-30, RQ-43, RQ-44, DC-29, DC-31, DC-33, M-26, M-28, M-30, M-51, M-52

진입 조건은 Phase 22 완료다.

- [ ] 병과 숙련과 진화(규칙서 15장)를 기병과 노병에서 시험한다. 노병의 단계별 효과(RL-1507)는 만들기 전에 규칙서에 먼저 적는다. 재미있으면 나머지 병과와 이름난 장수의 4단계까지 넓힌다.
- [ ] 충성과 포상, 탐색, 등용, 포로, 관직을 만든다. 탐색은 아직 규칙이 없으니 규칙서 6장에 먼저 적는다.
- [ ] 불, 포로, 수송에 쓰는 특기까지 30종이 모두 효과를 내는지 점검한다.
- [ ] 장수 작전 세 가지와 부대에서 빠진 장수의 능력 계산을 만든다.
- [ ] 즉각 외교와 역제안, 신용, 포로 교환을 만든다.

종료 조건은 AI끼리 여러 시드로 끝까지 진행해 멈춤, 일방적인 초반 붕괴, 휴전 남용이 없는 것이다.

## Phase 25 — Unity 첫 플레이 판: 중원 6도시 (예정)

Refs: RQ-20, RQ-21, RQ-22, RQ-24, RQ-25, RQ-26, RQ-27, RQ-28, RQ-40, RQ-46, DC-11, DC-21, DC-23, DC-24, DC-25, DC-26, M-21, M-22, M-48, M-54

진입 조건은 Phase 22~24 완료다.

- [ ] 중원 6도시의 시작 상황과 승리 조건, 시작 화면과 안내를 만든다.
- [ ] 나라의 행동력을 따로 둘지(RL-501), 효과음과 음악의 범위(DC-11), 전법을 쓸 때 장수의 얼굴이 크게 나오는 연출을 둘지 정한다.
- [ ] 안개, 추정 정보, 장수 작전, 협상 화면을 다듬는다.
- [ ] 초상화 원본의 오른쪽 아래에 남은 별 표시를 지운다.

종료 조건은 사용자가 M4 Mac에서 한 판을 시작해 끝까지 하는 것이다.

## Phase 26 — Unity 첫 플레이 판 Test Hardening (예정)

Refs: RQ-20, RQ-21, RQ-22, RQ-24, RQ-25, RQ-26, RQ-27, RQ-28, RQ-29, RQ-30, RQ-40, RQ-41, DC-24, DC-27, M-21, M-22, M-24, M-25, M-26, M-27, M-28, M-29, M-30, M-48, M-49

진입 조건은 Phase 25 완료다.

- [ ] 경계 상황, 저장 파일 호환, 긴 진행의 안정성을 시험한다.
- [ ] AI와 미리보기가 안개 속 정보를 새어 나가게 하지 않는지 시험한다.

종료 조건은 전체 자동 시험 통과다.

## Phase 27 — Unity 첫 플레이 판 Integration Test (예정)

Refs: RQ-20, RQ-21, RQ-22, RQ-23, RQ-24, RQ-25, RQ-26, RQ-27, RQ-28, RQ-29, RQ-30, RQ-40, RQ-41, RQ-42, RQ-43, RQ-44, RQ-45, RQ-46, DC-23, DC-25, DC-26, M-21, M-22, M-24, M-25, M-26, M-27, M-28, M-29, M-30, M-48, M-49, M-50, M-51, M-52, M-53, M-54

진입 조건은 Phase 26 완료다.

- [ ] macOS 빌드로 새 게임부터 승패까지 확인한다.

종료 조건은 M-21, M-22, M-24~M-30, M-48~M-54 통과다. Steam 출시 점검(M-23)은 출시 준비 때 따로 한다.
