# 지난 기록 3 — 공성: 병기와 성벽 (Phase 21)

2027-01-02에 공성 병기, 수도의 두꺼운 성벽, 관문을 돌아가는 숨은 산길을 만든 기록이다. 앞으로 할 일은 [구현 계획](../IMPLEMENT.md)에 있다. 이 파일은 끝난 일의 기록이므로 더 고치지 않는다. 글에 나오는 "지금"은 그 단계를 만들던 때다.

## Phase 21 — 공성: 병기와 성벽 (완료)

Refs: RQ-38, DC-29, DC-48, DC-50, DC-51, DC-52, DC-53, M-43, M-45, M-46, M-47, M-55

진입 조건은 Phase 20 완료다. 길목의 싸움(RQ-38)에서 남은 성벽 쪽을 마친다.

- [x] Phase 21-1: 충차와 정란을 만들고, 수도의 두꺼운 성벽을 병기로 무너뜨리는 낙양 전장을 만든다(RL-404, RL-409, RL-420~423).
- [x] Phase 21-2: 막힌 관문을 돌아가는 숨은 산길을 만든다(RL-424~428). 부장을 보내 찾고, 관문의 뒤를 친다.

종료 조건은 큰 성을 사람 손으로 칠 때와 병기로 칠 때의 차이가 뚜렷하고, 지키는 쪽과 치는 쪽의 승률이 크게 기울지 않는 것이다.

2027-01-02에 닫았다. AI끼리 300판의 승률은 낙양 54/46, 호로관 55/45다. 병기와 산길의 재미와 난이도는 [수동 검증표](../MANUAL_TEST_CHECKLIST.md)에서 계속 확인한다(M-47, M-55).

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

### Phase 21-2 결과 (2027-01-02)

- **숨은 산길**: 호로관의 북쪽과 남쪽 산에 길을 하나씩 두었다. 조조군은 처음부터 알고, 여포군에게는 산으로 보인다. 산길은 지형이 아니라 세력의 지식이라, 모르는 쪽의 지도와 미리보기에는 나오지 않는다. 한 턴에 세 칸을 가고 한 칸마다 병사 2%와 기력 3을 잃으며, 산길에서는 20% 더 다치고 물러나지 못한다. 관문의 안쪽에서 치면 성벽이 두껍지 않다.
- **부장 보내기**: 부장이 있는 부대의 카드에 [산길 찾기]를 두었다. 누르면 뒤질 산이 초록색으로 보이고, 장수마다 걸리는 턴과 그동안 잃는 능력, 특기를 적는다. 지력이 높을수록 빨리 온다. 상대는 부장이 자리를 비운 것만 기록과 이름표에서 본다.
- **화면**: 아는 산길만 땅 위에 끊어진 선으로 그린다. 산길로 들어서는 칸을 누르면 바로 움직이지 않고 잃을 병사와 기력을 보여 준 뒤 묻는다. 부대는 산길에서 좁게 줄지어 간다. 전장의 땅에는 산길 둘과 길이 없는 골 넷을 똑같이 낮춰, 땅을 보고 짐작은 하되 길인지는 찾아봐야 알게 했다.
- **AI**: 치는 AI는 첫 턴에 부장을 보내고, 관문 앞에서 싸울 세 부대를 남긴 뒤 한두 부대를 산길로 돌린다. 지키는 AI는 적이 산길에 들어서면 가까운 부대를 출구로 보낸다.
- **호로관의 승률** (300판, 조조군/여포군): AI끼리 55/45, 조조군을 지휘하면 56/44, 여포군을 지휘하면 34/66, 가운데 11턴. 모든 판에서 산길로 갔고, AI끼리는 300판 가운데 121판에서 뒤를 쳤다. 산길을 얻은 여포군이 앞서서 수비병을 8,000에서 8,800으로, 성벽을 7,000에서 7,900으로 올렸다. 조조군이 대응 하나만 고집하면 맞받아치기 38%, 굳게 지키기 59%, 흘려 물러나기 54%다. 복양 38/62, 연진 58/42, 낙양 54/46은 그대로다.
- **고친 것**: 산길로 가서 치는 미리보기가 가면서 잃는 병사를 빼지 않던 것과, 관문 바로 뒤가 적으로 차 있으면 AI가 돌아갈 생각을 하지 않던 것을 고쳤다.
- **남은 것**: 여포군을 지휘하면 34/66으로 기울어 있다. 난이도는 사용자가 해 본 뒤 맞춘다.
- **속도** (M4, 2880×1790, 담채): 호로관 평균 51.5, 느린 1%는 44.9 FPS.
- **확인**: 명령줄 시험 173개, Unity 시험 244개 통과. M4 앱에서 진궁을 보내 길을 찾고, 장료를 산길로 보내 조조군이 막으러 오는 것을 보았다. 지키는 쪽에서는 빈자리의 알림과, 두 부대가 산길로 돌아오는 것을 보았다. 재미와 난이도는 사용자가 볼 것(M-55).

Files:
- `core-tests/Balance.cs` (modified)
- `core-tests/Watch.cs` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `docs/history/siege.md` (added)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Shaders/Road.shader` (modified)
- `unity/Assets/Scripts/Tests/TrailViewTests.cs` (added)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Ground.cs` (modified)
- `unity/Assets/Scripts/View/HexPaint.cs` (modified)
- `unity/Assets/Scripts/View/Scatter.cs` (modified)
- `unity/Assets/Scripts/View/TrailPaths.cs` (added)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-hulao.json` (modified)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Events.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/HexMap.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Movement.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Trails.cs` (added)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/TestBattle.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/TrailTests.cs` (added)
