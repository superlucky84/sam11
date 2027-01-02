# 구현 계획

앞으로 할 일만 적는다. 단계는 만든 차례가 아니라 **주제**로 나눈다.

## 인수인계

현재 상태, 완료 항목, 다음 재개 지점은 [handsoff.md](../handsoff.md)에서 확인한다.

## 끝난 단계

| 단계 | 내용 | 기록 |
|---|---|---|
| Phase 0~18-1 | 브라우저에서 만든 웹판 (동결) | [history/web.md](history/web.md), 그때의 요구사항과 설계는 [history/web-contract.md](history/web-contract.md) |
| Phase 19~20 | Unity 기반, 첫 전투, 전국 지도, 나라 살림, 길목의 싸움(성의 사격, 관문, 항구와 배, 화살탑과 쇠사슬) | [history/unity-first-battle.md](history/unity-first-battle.md) |
| Phase 21 | 공성: 충차와 정란, 수도의 두꺼운 성벽, 관문을 돌아가는 숨은 산길 | [history/siege.md](history/siege.md) |

## 문서를 쓰는 법

- 한 단계는 주제 하나를 다루고, 작은 단계(`Phase 21-1`)로 나눠 하나씩 커밋한다. 작은 단계가 끝나면 그 단계 아래에 결과와 `Files:`를 적는다.
- 단계를 닫으면 내용을 `docs/history/`로 옮기고 위의 표에 한 줄만 남긴다. 보관한 기록은 고치지 않는다.
- 규칙서는 아직 한 파일로 둔다. Phase 22에서 도시를 빼앗고 부대를 내보내게 되면 전투, 나라 살림, 지도와 인물의 세 파일로 나눈다. 규칙 번호(RL)는 그대로 쓴다.
- 규칙서의 "대조 필요" 항목은 그 규칙을 만들기 전에 대조한다.
- 검사는 `docatlas check docs/IMPLEMENT.md docs/history/*.md --strict`로 한다.

## Phase 22 — 나라 살림과 전쟁 잇기 (진행 중)

Refs: RQ-21, RQ-25, RQ-31, RQ-36, RQ-38, RQ-40, RQ-41, RQ-42, RQ-46, RQ-47, DC-22, DC-24, DC-27, DC-44, DC-54, DC-55, DC-56, DC-57, DC-58, M-21, M-36, M-48, M-49, M-50, M-56, M-57, M-58, M-59

진입 조건은 Phase 21 완료와 규칙서 4~6장 대조 완료다. 대조는 2027-01-02에 마쳤고, 자료가 없는 것은 이 게임의 규칙으로 정했다(규칙서의 "자료").

- [x] Phase 22-1: 부대를 꾸려 보내고, 싸우고, 빼앗는다. 내 도시에서 부대를 꾸려 내보내면 길을 따라 행군해 복양의 싸움에 지원군으로 들어간다. 이기면 복양의 땅과 시설과 살림을 이어받고, 지거나 물러나면 돌아와 다시 칠 수 있다. 병사의 기력과 훈련을 더한다(RL-430~444).
- [x] Phase 22-2: 길이 닿으면 도시, 관문, 항구 어디든 친다(사용자 결정 2027-01-02, RL-444). 전장을 그리지 않은 곳은 전국 지도의 땅에서 전장을 만든다. 싸움이 여러 곳에서 벌어져도 오갈 수 있게 하고, 길목을 얻은 부대가 다음 곳으로 나아가게 한다. 공성 병기를 만드는 병기창을 더한다(RL-446~451, DC-55).
- [x] Phase 22-3: 다른 나라도 살림을 하고 쳐들어온다. 본 정보만으로 거점을 지키고 공격한다. 모든 나라에 장수를 두고, 다가오는 부대와 남의 싸움을 지도에 보이고, 멸망과 통일로 한 판을 끝낸다(RL-450, RL-452~459, DC-56).
- [x] Phase 22-3b: 전법을 보강한다(사용자 요청 2027-01-02). 극병의 끌어오기를 비롯해 병과마다 둘째 전법을 두고, 전법마다 다른 몸짓과 붓자국 효과를 보인다(RL-203, RL-226, RL-227, DC-57).
- [x] Phase 22-4: 부대의 보급로를 둔다(사용자 결정 2027-01-03). 떠나온 도시에서 가장 짧은 길의 길목이 모두 내 것이면 초록이고 회복이 빠르다. 끊기면 붉어지고 병량과 기력과 정신력이 더 빨리 줄어든다. 부대 이름표에 정신력을 보인다(RL-460~462, DC-58).
- [ ] Phase 22-4b: 길에서 만나 싸운다(사용자 결정 2027-01-03). 전국 지도에서 적 부대를 목표로 고르고, 길목에서 마주치면 그 자리의 땅에서 싸운다. 승리와 패배를 없애고 부대마다 목표만 둔다. 목표는 싸우는 중에도 바꾸고, 이루면 다음 목표를 기다린다.
- [ ] Phase 22-4c: 장수가 이끄는 수송대로 금, 병량, 병사, 무기를 나른다. 내 도시와 길목뿐 아니라 나가 있는 전투 부대를 직접 지정해 보낼 수 있다(사용자 결정 2027-01-03). 지니고 간 병량보다 오래 싸우게 하는 수단이다. 에워싸인 도시나 싸우는 부대에 보내면 지원군처럼 전장에 나타나 곁의 부대에 나눠 준다. 길에서 적에게 덮칠 수도 있다.
- [ ] Phase 22-4d: 먼 도시를 군단으로 묶어 지침을 주고 맡긴다(RL-605). 전선으로 물자를 보내는 것도 지침으로 한다.
- [ ] Phase 22-5: 저장하고 이어 하기. 저장과 복원, 같은 시드와 명령의 결과가 같은지 시험한다.
- [ ] Phase 22-6: 규칙서를 세 파일로 나눈다. 사용자가 전투를 해 본 뒤 웹판 코드와 웹판용 도구 설정을 저장소에서 지운다.

종료 조건은 도시 하나에서 시작해 병사를 모으고, 다른 나라의 도시를 빼앗아 살림을 잇는 것이다.

### Phase 22-1 결과 (2027-01-02)

- **부대 꾸리기**: 전국 지도에서 내 도시나 칠 도시를 누르고 [부대 꾸리기]를 연다. 장수의 얼굴과 능력, 병과 적성을 보고 주장과 부장을 고르며, 병사와 무기와 병량을 정한다. 공격력과 방어력, 쓸 수 있는 전법, 닿는 턴, 도시에 남는 병사와 병량을 보내기 전에 보여 준다. 치러 갈 때는 처음부터 [장수에게 맡기기]로 꾸려 두고, 고치고 싶은 것만 고친다. 내 도시로 옮길 때는 병사 없이 장수만 말을 타고 갈 수도 있다.
- **행군과 지원군**: 보낸 부대는 길과 길목을 따라 지도 위를 걷는다. 그 턴에는 취소하고, 가는 중에는 돌아오게 할 수 있다. 복양에 닿으면 온 길 쪽의 전장 가장자리에서 걸어 들어와 바로 명령을 받는다. 병량은 길에서도 줄고, 떨어지면 병사가 달아난다.
- **물러나기와 다시 치기**: 부대마다 싸움터에서 물릴 수 있다. 잃을 병사와 돌아가는 턴을 보여 준 뒤 한 번 더 묻는다. 모두 물리면 싸움이 끝나고, 다시 꾸려 보내면 새 싸움이 벌어진다. 이때 여포군은 성 밖으로 나와 맞선다.
- **점령**: 복양을 빼앗으면 얻은 것을 창으로 보여 주고, 시설과 금과 병량과 무기를 이어받아 바로 다스린다. 지도의 색이 바뀌고, 도시를 모두 잃은 여포군은 사라진다. 다른 도시와 길목은 다음 작은 단계에서 친다.
- **기력과 훈련**: 도시의 병사에게 기력을 두었다. 새로 모은 병사는 기력이 낮고, 병영에서 훈련하면 오른다. 꾸린 부대는 그 기력으로 싸움을 시작한다.
- **연습 전투**: 호로관, 연진, 낙양의 전장은 나라와 따로 치르는 연습으로 바꿨다. 하던 판은 그대로 기다린다.
- **바꾼 시작**: 진류에서 복양으로 길이 이어지도록 여양 항구를 처음부터 조조군의 것으로 두었다.
- **복양의 승률** (300판, AI끼리, 조조군이 복양을 얻은 판): 지원군이 없으면 37%, 진류에서만 보내면 71%, 허창에서도 보내면 93%, 낙양까지 보내면 95%다. 아직 아무도 쳐들어오지 않아 도시를 비우고 모두 보내는 것이 늘 이롭다. 다른 나라가 쳐들어오는 Phase 22-3에서 다시 맞춘다. 호로관 55/45, 연진 58/42, 낙양 54/46은 그대로다.
- **고친 것**: 장수가 많으면 도시 카드가 화면을 넘던 것(알맞은 몇 명만 먼저 보이고 [더 보기]로 편다), 새 싸움에 들어갈 때 내 부대가 화면 밖에 있던 것을 고쳤다.
- **속도** (M4, 2880×1790, 담채): 복양 평균 61.3, 느린 1%는 55.0 FPS. 전국 지도 53.6, 허창 둘레 73.9 FPS.
- **확인**: 명령줄 시험 190개, Unity 시험 262개 통과. M4 앱에서 진류에서 부대를 보내 지원군이 닿고, 복양을 빼앗아 다스리는 데까지 갔다. 모두 물러난 뒤 다시 쳐 새 싸움이 열리는 것, 장수만 보내기, 돌아오게 하기, 훈련 창, 연습 전투에서 돌아오기, 처음부터 다시를 보았다. 꾸리는 재미와 번거로움은 사용자가 볼 것(M-50).

Files:
- `core-tests/Balance.cs` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Scripts/Tests/AtlasTests.cs` (modified)
- `unity/Assets/Scripts/View/ArmyDesk.cs` (added)
- `unity/Assets/Scripts/View/Atlas.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/Battles.cs` (modified)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/CityDesk.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/Continent.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/MusterDesk.cs` (added)
- `unity/Assets/Scripts/View/Pane.cs` (modified)
- `unity/Assets/Scripts/View/Roads.cs` (modified)
- `unity/Assets/Scripts/View/Troops.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/battle-puyang.json` (modified)
- `unity/Assets/StreamingAssets/Data/civics.json` (modified)
- `unity/Assets/StreamingAssets/Data/nation-196.json` (modified)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Assets/StreamingAssets/Data/world-196.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/Army.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Campaign.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Civics.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Events.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Nation.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Passage.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/WorldMap.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CampaignTests.cs` (added)

### Phase 22-2 결과 (2027-01-02)

- **어디든 치기**: 전국 지도에서 남의 도시, 관문, 항구를 누르면 지키는 병사와 성벽이 보이고 [부대를 꾸려 치기]로 이어진다. 길이 닿으면 아무리 멀어도 보낼 수 있고, 가는 턴만큼 병량이 든다. 남의 길목이 막으면 "가는 길을 강릉이 막고 있습니다"처럼 알려 주고 [강릉부터 치기]를 내놓는다. 허창에서 시작하면 장강 북쪽은 거의 다 바로 닿고, 장강 남쪽과 촉은 길목부터 열어야 한다.
- **지도에서 떼어 낸 전장**: 손으로 그린 네 곳을 뺀 81곳의 전장을 전국 지도의 산, 강, 길, 바다에서 만든다. 관문은 양옆이 산으로 막히고, 항구와 강둑의 성에는 배를 대는 모래톱이 있으며, 작은 강에는 여울이 있다. 배로만 닿는 곳(하양, 포판, 임진, 영거)은 배를 탄 채 싸움을 시작한다.
- **여러 싸움**: 싸움이 여러 곳에서 함께 벌어진다. 새 싸움이 벌어지거나 끝나면 창으로 알리고, 아래 창과 전국 지도에서 싸움터를 오간다. 보고 있지 않은 싸움은 장수들이 알아서 치르고, 줄어든 병사와 성벽을 기록에 남긴다.
- **길목과 머무는 부대**: 빼앗은 관문과 항구에는 부대가 머문다. [다른 곳으로 보내기]로 그 자리에서 다음 도시로 나아간다. 걸리는 턴, 남을 병량, 그곳을 지키는 힘을 먼저 보여 준다.
- **병기창**: 성 밖의 땅에 짓고 충차나 정란을 한 대씩 만든다. 만든 병기는 부대 꾸리기의 병과로 나온다. 싸움터의 이름("완 공방")과 헷갈려 시설의 이름을 공방 대신 병기창으로 정했다.
- **고친 것**: 막힌 길목을 지도 끝의 고원으로 돌아가던 길을 막았다. 관문의 길이 성벽 옆으로 새던 것, 떼어 낸 전장의 가장자리에 없던 못과 섬이 생기던 것을 고쳤다.
- **맡겨 꾸린 부대의 승률** (40판, 보지 않는 싸움): 완은 허창만 보내면 0%, 진류까지 두 부대면 100%. 여남 60%와 99%, 무관 0%와 100%. 창정, 신야는 한 부대로 100%. 큰 도시(업, 장안, 수춘)는 두 부대로 0%다. 손으로 그린 네 전장의 승률은 그대로다(복양 37/63, 호로관 55/45, 연진 58/42, 낙양 54/46).
- **아직**: 장수 자료가 있는 나라는 넷뿐이라 나머지 도시는 수비병과 성벽으로만 지킨다(RL-450). 다른 나라가 쳐들어오지 않아 도시를 비워도 벌이 없다(Phase 22-3).
- **속도** (M4, 2880×1790, 담채): 복양 평균 63.4, 느린 1%는 58.5 FPS. 전국 지도 55.1, 떼어 낸 전장(무관) 57.8 FPS. 전장 하나를 만드는 데 5~14ms, 모든 거점까지 거리를 재는 데 40ms 안쪽이다.
- **확인**: 명령줄 시험 205개, Unity 시험 277개 통과. M4 앱에서 완, 여남, 무관, 하양, 창정, 강릉으로 부대를 보내 전장을 열고, 두세 싸움을 오가고, 창정을 빼앗아 부대가 머무는 것, 이궐관에 머물던 부대를 완으로 돌리는 미리보기, 병기창을 짓고 충차를 만들어 부대로 고르는 것을 보았다. 먼 원정의 재미와 번거로움은 사용자가 볼 것(M-56).

Files:
- `art/facility.py` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Models/site_workshop.fbx` (added)
- `unity/Assets/Scripts/Tests/AtlasTests.cs` (modified)
- `unity/Assets/Scripts/View/ArmyDesk.cs` (modified)
- `unity/Assets/Scripts/View/Atlas.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/Castle.cs` (modified)
- `unity/Assets/Scripts/View/CityDesk.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/Continent.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Estate.cs` (modified)
- `unity/Assets/Scripts/View/Field.cs` (modified)
- `unity/Assets/Scripts/View/Ground.cs` (modified)
- `unity/Assets/Scripts/View/MusterDesk.cs` (modified)
- `unity/Assets/Scripts/View/Outpost.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/civics.json` (modified)
- `unity/Assets/StreamingAssets/Data/nation-196.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/Army.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Campaign.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Civics.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FieldMaker.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Nation.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Passage.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/WorldMap.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CampaignTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/FieldMakerTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/FrontTests.cs` (added)

### Phase 22-3 결과 (2027-01-02)

- **살아 움직이는 천하**: 19세력이 저마다 시설을 짓고, 병사를 모으고, 이길 만한 곳으로 쳐들어간다. 사람과 같은 규칙과 명령만 쓰고 덤은 없다. 넉 달 동안은 잠잠하고, 그 뒤로 지도의 색이 계속 바뀐다. 남끼리의 싸움은 지도에 "남의 싸움"으로 보이고, 주인이 바뀌면 소문으로 기록에 남는다.
- **장수 163명**: 15개 나라에 장수 115명을 더해 모든 나라에 군주와 장수가 있다. 초상화가 아직 없는 장수는 무장과 문관의 먹 그림자로 보인다. 깃발의 글자도 세력마다 군주의 성으로 만들었다.
- **쳐들어오는 부대**: 내 땅에서 900m 안에 들어온 남의 부대가 표지판으로 보인다. 내 땅으로 오면 붉은 길과 남은 턴이 보이고, 누르면 카드에서 바로 지원군을 보낼 수 있다.
- **지키는 싸움**: 적이 닿으면 창으로 알리고 전장을 연다. 쉬던 장수들이 성 밖으로 나와 맞선다. [부대 꾸리기]의 [성 밖으로 나가 싸우기]로 부대를 더 내보내면 다음 턴에 성문을 나선다. 적의 이름표는 바탕이 붉어, 나라의 색이 비슷해도 헷갈리지 않는다.
- **한 판의 끝**: 도시를 모두 잃으면 멸망, 모두 얻으면 통일 창이 뜬다. 멸망한 뒤에도 지도를 둘러볼 수 있다.
- **고친 것**: 빼앗은 도시의 시설이 이웃과 이어지지 않고 키울 수도 없던 오류를 고쳤다(Phase 22-1부터 있었다). 나라마다 규칙 자료를 따로 읽어 같은 시설을 다른 것으로 보았기 때문이다.
- **균형** (16판 108턴, 모두 AI): 도시 싸움에서 치는 쪽이 이기는 비율은 해마다 62~69%, 사라지는 나라는 첫해 1.5, 둘째 해 2.1, 셋째 해 0.5개다. 여포, 장양, 원술, 장수가 먼저 무너지고 원소와 유표가 커진다. 조조는 세 곳에서 시작해 평균 3.4곳이다. 내가 아무것도 하지 않으면 첫해는 모두 버티고, 셋째 해까지 68%가 멸망한다. 400턴 8판도 멈추지 않는다. 통일까지 가는 판은 아직 없고 후반으로 갈수록 싸움이 준다.
- **전장의 균형** (300판, AI끼리): 복양 34/66(전에는 37/63), 호로관 55/45, 연진 58/42, 낙양 54/46. 이기기 어려워진 부대가 물러나게 되어 복양만 조금 바뀌었다.
- **속도** (M4, 2880×1790, 담채): 40턴을 이어 재면 한 턴은 대개 6~120ms다. 길을 처음 만드는 첫 턴과, 땅의 주인이 바뀌어 지도를 다시 칠하는 턴은 0.2~0.3초다. 복양 전장 59.3, 느린 1%는 49.7 FPS. 전국 지도 52.2, 허창 전장 60.0 FPS.
- **아직**: 나라 AI는 병기창을 짓지 않아 충차와 정란을 쓰지 않는다. 외교가 없어 이로우면 누구든 친다(13장). 새 장수의 초상화는 Phase 25에서 채운다.
- **확인**: 명령줄 시험 216개, Unity 시험 288개 통과. M4 앱에서 유표군이 허창으로 쳐들어오는 것을 미리 보고, 전장에서 지키고, 성문으로 부대를 더 내보내고, 적의 지원군이 오는 것을 보았다. 사람이 하는 차례대로 [진행]을 되풀이해 60턴과 50턴을 이어 해 멈추지 않는 것과, 멸망 창과 둘러보기를 확인했다. 통일 창은 엔진 시험으로만 확인했다. 지키는 재미와 세기는 사용자가 볼 것(M-57).

Files:
- `art/build.py` (modified)
- `art/silhouette.py` (added)
- `core-tests/TestRunner.cs` (modified)
- `core-tests/World.cs` (added)
- `core-tests/run.sh` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Banners/gongsun_du.png` (added)
- `unity/Assets/Art/Resources/Banners/gongsun_zan.png` (added)
- `unity/Assets/Art/Resources/Banners/han_sui.png` (added)
- `unity/Assets/Art/Resources/Banners/hua_xin.png` (added)
- `unity/Assets/Art/Resources/Banners/kong_rong.png` (added)
- `unity/Assets/Art/Resources/Banners/li_jue.png` (added)
- `unity/Assets/Art/Resources/Banners/liu_biao.png` (added)
- `unity/Assets/Art/Resources/Banners/liu_zhang.png` (added)
- `unity/Assets/Art/Resources/Banners/ma_teng.png` (added)
- `unity/Assets/Art/Resources/Banners/shi_xie.png` (added)
- `unity/Assets/Art/Resources/Banners/sun_ce.png` (added)
- `unity/Assets/Art/Resources/Banners/yuan_shao.png` (added)
- `unity/Assets/Art/Resources/Banners/zhang_lu.png` (added)
- `unity/Assets/Art/Resources/Banners/zhang_xiu.png` (added)
- `unity/Assets/Art/Resources/Banners/zhang_yang.png` (added)
- `unity/Assets/Art/Resources/Portraits/general.jpg` (added)
- `unity/Assets/Art/Resources/Portraits/scholar.jpg` (added)
- `unity/Assets/Scripts/View/ArmyDesk.cs` (modified)
- `unity/Assets/Scripts/View/Art.cs` (modified)
- `unity/Assets/Scripts/View/Atlas.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CityDesk.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/MusterDesk.cs` (modified)
- `unity/Assets/Scripts/View/Realm.cs` (modified)
- `unity/Assets/Scripts/View/Roads.cs` (modified)
- `unity/Assets/StreamingAssets/Data/civics.json` (modified)
- `unity/Assets/StreamingAssets/Data/dispositions.json` (modified)
- `unity/Assets/StreamingAssets/Data/nation-196.json` (modified)
- `unity/Assets/StreamingAssets/Data/officers.json` (modified)
- `unity/Assets/StreamingAssets/Data/world-196.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/Army.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Campaign.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Civics.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Nation.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Outlook.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Passage.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Regent.cs` (added)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CampaignTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/FrontTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/RivalTests.cs` (added)

### Phase 22-3b 결과 (2027-01-03)

- **둘째 전법 다섯**: 기병 가로지르기(뚫고 뒤 칸으로 나감), 창병 꿰뚫기(뒤에 선 적도 찌름), 극병 걸어 당기기(한 칸 끌어옴, 굳게 지켜도 끌려감), 노병 화살비(옆에 붙어 선 적도 맞음), 검병 파고들기(자리를 맞바꿈). 그 병과 적성이 A 이상인 장수가 주장이나 부장에 있어야 쓴다. 모자라면 단추가 흐리게 보이고 이유가 적힌다.
- **전법마다 다른 몸짓**: 기병은 물러섰다가 달려들고, 창병은 나란히 밀거나 길게 찌르고, 극병은 발밑을 쓸거나 걸어서 뒷걸음친다. 노병은 낮고 곧게 쏘거나 하늘로 세 번 쏘고, 검병은 두 번 베거나 적을 지나쳐 돌아선다. 궤적은 먹과 흰 붓자국으로 그리고, 부딪칠 때 먹이 튀며 화면이 조금 흔들린다. 장수 전법은 금빛이다. 하나에 2.5~4초다.
- **미리 보기**: 전법을 고르면 누가 어느 칸으로 가는지 화살표로 보이고, 함께 다칠 부대의 이름과 피해가 나온다. 적이 쓸 때의 대응 창에서도 같다.
- **밀려나는 모습**: 밀리거나 끌려가는 부대가 등을 보이지 않고 적을 본 채 물러난다. 뒤로 돌 때 병사들이 한가운데로 뭉치던 것도 고쳤다.
- **맑은 담채**: 사용자가 담채가 뿌옇다고 했다. 재 보니 땅의 가운데 밝기(0~255)가 사실 화풍에서는 104~124인데 담채에서는 166~180이었다. 이제 135~151이다. 수묵과 사실은 그대로다.
- **전장의 균형** (300판, AI끼리): 복양 32/68(전에는 34/66), 호로관 46/54(55/45), 연진 64/36(58/42), 낙양 61/39(54/46). AI도 새 전법을 쓴다. 처음에는 화살비가 너무 세서 낮췄다.
- **천하** (4판 300턴, 모두 AI): 멈추지 않는다.
- **속도** (M4, 2880×1790, 담채): 복양 평균 62.0, 느린 1%는 56.9 FPS. 전국 지도 53.0 FPS.
- **아직**: 배 위에서는 전과 같이 노병의 전법만 쓴다. 이름난 장수의 전법은 아직 네 명뿐이다. 전법 때의 얼굴 연출은 정하지 않았다.
- **확인**: 명령줄 시험 227개, Unity 시험 299개 통과. M4 앱에서 시험용 전장을 만들어 기본 전법 열과 장수 전법 둘을 이어 찍어 보았고, 싸움을 찾아가며 40턴을 이어 해 멈추지 않는 것을 확인했다. 보는 재미와 길이는 사용자가 볼 것(M-58).

Files:
- `core-tests/Balance.cs` (modified)
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Shaders/Arrow.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Ink.shader` (modified)
- `unity/Assets/Art/Resources/Shaders/Stroke.shader` (added)
- `unity/Assets/Scripts/View/Arrows.cs` (modified)
- `unity/Assets/Scripts/View/Brushwork.cs` (modified)
- `unity/Assets/Scripts/View/CameraRig.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Maneuvers.cs` (added)
- `unity/Assets/Scripts/View/SoldierMotion.cs` (modified)
- `unity/Assets/Scripts/View/Strokes.cs` (added)
- `unity/Assets/Scripts/View/Troops.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Assets/StreamingAssets/Data/tactics.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/AutoPilot.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Events.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/BattleTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/TacticTests.cs` (added)
- `unity/Packages/com.sam11.core/Tests/TrailTests.cs` (modified)

### Phase 22-4 결과 (2027-01-03)

- **보급로**: 떠나온 도시에서 부대까지 가장 짧은 길의 관문과 항구가 모두 내 것이면 이어지고, 하나라도 남의 것이거나 에워싸이면 끊긴다. 근거지는 도시만 된다. 사이에 길목이 없는 이웃 도시를 칠 때는 늘 이어져 있다.
- **표시**: 전국 지도의 표지판, 전장의 이름표, 부대 목록에 초록 [보급]과 붉은 [보급 끊김]이 붙는다. 이름표에 정신력도 보인다. 끊기거나 다시 이어지면 까닭별로 한 줄씩 알린다.
- **[보급로 보기]**: 부대를 눌러 켜면 근거지에서 부대까지의 길이 선으로 흐른다. 막힌 곳부터는 붉고, 어디를 누가 막았는지 표시가 선다. 전장의 부대에서도 켤 수 있다.
- **효과**: 이어져 있으면 병량이 평소대로 줄고 기력과 정신력이 빨리 돌아온다. 끊기면 병량이 1.5배로 줄고, 기력과 정신력이 열흘마다 3씩 내려간다.
- **바꾼 것**: 처음에는 도시의 병량이 저절로 오게 만들었다. 재 보니 이웃한 도시를 치는 부대 하나(5,000명)의 병량이 58턴까지 이어져 끊길 일이 없었다. 사용자 결정으로 저절로 채우는 것을 빼고 줄어드는 빠르기를 바꿨다.
- **미리 보기**: 부대를 꾸리거나 갈 곳을 바꿀 때 그곳에서 보급이 이어질지 보인다. 병량이 버티는 턴은 가는 길과 그곳에서 끊기는 것까지 밟아 가며 세어 실제와 같다. 권하는 병량에도 더 먹을 것이 들어 있다.
- **시작할 때의 모습**: 허창에서 갈 수 있는 59곳 가운데 16곳은 보급이 끊긴다. 장안은 동관, 하내는 하양, 여강은 소관이 막는다. 같은 하내라도 진류에서 떠나면 이어진다.
- **천하** (6판 216턴, 모두 AI): 나라들의 흥망은 전과 비슷하다. 한 턴 평균 27ms, 느린 1% 108ms다.
- **속도** (M4, 2880×1800, 담채): 보급로를 켠 전국 지도 평균 53.4 FPS.
- **확인**: 명령줄 시험 241개, Unity 시험 313개 통과. M4 앱에서 진류에서 복양(이어짐), 허창에서 하내(하양에서 끊김)를 보았다. 싸움에서 느껴지는 차이는 사용자가 볼 것(M-59).

Files:
- `docs/DESIGN.md` (modified)
- `docs/IMPLEMENT.md` (modified)
- `docs/MANUAL_TEST_CHECKLIST.md` (modified)
- `docs/REQUIREMENTS.md` (modified)
- `docs/RULES.md` (modified)
- `handsoff.md` (modified)
- `unity/Assets/Art/Resources/Shaders/Road.shader` (modified)
- `unity/Assets/Scripts/View/ArmyDesk.cs` (modified)
- `unity/Assets/Scripts/View/Battlefield.cs` (modified)
- `unity/Assets/Scripts/View/CommandDesk.cs` (modified)
- `unity/Assets/Scripts/View/DevCapture.cs` (modified)
- `unity/Assets/Scripts/View/Director.cs` (modified)
- `unity/Assets/Scripts/View/Hud.cs` (modified)
- `unity/Assets/Scripts/View/MusterDesk.cs` (modified)
- `unity/Assets/Scripts/View/Roads.cs` (modified)
- `unity/Assets/Scripts/View/Words.cs` (modified)
- `unity/Assets/StreamingAssets/Data/civics.json` (modified)
- `unity/Assets/StreamingAssets/Data/rules.json` (modified)
- `unity/Packages/com.sam11.core/Runtime/Army.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battle.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/BattleState.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Battlefield.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Campaign.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Civics.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Combat.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/FactionView.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/GameData.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Korean.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Passage.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Rules.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Strategist.cs` (modified)
- `unity/Packages/com.sam11.core/Runtime/Supply.cs` (added)
- `unity/Packages/com.sam11.core/Tests/CampaignTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/CombatTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/FrontTests.cs` (modified)
- `unity/Packages/com.sam11.core/Tests/SupplyTests.cs` (added)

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
