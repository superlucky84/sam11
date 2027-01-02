using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Sam11.View
{
    /// <summary>
    /// 개발용. 실행할 때 준 인자대로 마우스와 글쇠를 흉내 내 조작하고, 화면을 찍고, 초당 프레임 수를 잰 뒤 끝낸다.
    /// -shot 저장경로 -size 가로x세로 -density 배율 -seed 시드
    /// -do "할 일; 할 일": look 열,행,회전,거리 | unit 장수 | cell 열,행 | press 단추 | key 글쇠 | idle (명령하거나 대응할 수 있을 때까지) | wait 초 | fps 초 | shot 이름
    /// city 도시나 길목,거리 | tap 도시나 길목 | plot 도시,땅 번호 (그 땅을 누른다) | pass 턴 (나라 살림만 보낸다)
    /// charge: 내 부대 모두에게 거점으로 진격하라고 맡긴다 | army 장수: 길 위의 그 부대를 누른다
    /// send 출발 도시,갈 곳: 장수에게 맡겨 꾸린 부대를 보낸다 | visit 싸움터: 그 전장을 펼친다 (모두 영문 id)
    /// turn 글쇠: 진행하고, 대응을 물을 때마다 그 글쇠로 답해 다음 내 차례까지 간다
    /// eye 가로,세로 (화면 비율): 그 자리에 보이는 땅과 거리를 적는다 | zoom 가로,세로,양: 그 자리를 붙잡고 확대한다
    /// drag 시작x,시작y,끝x,끝y (화면 비율): 끌면서 잡은 땅이 마우스에서 얼마나 벗어나는지 잰다
    /// </summary>
    public sealed class DevCapture : MonoBehaviour
    {
        private Battlefield _field;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            if (Value("-density") is string density) Battlefield.Density = float.Parse(density);
            if (Value("-seed") is string seed) Battlefield.Seed = uint.Parse(seed);
            // -battle 연습할 전장의 자리,세력 (예: hulao,wei). 없으면 하던 판이다.
            // 시험용 전장은 파일의 경로로도 연다.
            if (Value("-battle") is string file && file.Contains(".json"))
                Battles.Choose(new BattleSite { File = file.Split(',')[0], Name = "시험", PlaceId = file.Split(',')[2], Sides = new (string, string)[0] }, file.Split(',')[1]);
            else if (Value("-battle") is string battle && Battles.At(battle.Split(',')[0]) is BattleSite site) Battles.Choose(site, battle.Split(',')[1]);
            if (Value("-size") is string size)
            {
                int[] wh = size.Split('x').Select(int.Parse).ToArray();
                Screen.SetResolution(wh[0], wh[1], FullScreenMode.Windowed);
            }
            CommandDesk.Remember = Value("-shot") == null;
            if (Value("-shot") != null) DontDestroyOnLoad(new GameObject("DevCapture").AddComponent<DevCapture>().gameObject);
        }

        private static string Value(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private IEnumerator Start()
        {
            yield return null;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Debug.Log($"[측정] 켜고 나서 첫 화면까지 {Time.realtimeSinceStartup:0.0}초");
            yield return new WaitForSecondsRealtime(1.5f);
            foreach (string step in (Value("-do") ?? "shot").Split(';').Select(s => s.Trim()).Where(s => s.Length > 0))
            {
                _field = FindFirstObjectByType<Battlefield>();
                string[] words = step.Split(new[] { ' ' }, 2);
                yield return Do(words[0], words.Length > 1 ? words[1] : "");
            }
            Application.Quit();
        }

        private static HexCoord Cell(string text)
        {
            int[] at = text.Split(',').Select(int.Parse).ToArray();
            return Hex.FromOffset(at[0], at[1]);
        }

        private IEnumerator Do(string what, string with)
        {
            switch (what)
            {
                case "look":
                    string[] v = with.Split(',');
                    _field.Rig.Look(Field.Center(Cell($"{v[0]},{v[1]}")), float.Parse(v[2]), float.Parse(v[3]), true);
                    yield return new WaitForSecondsRealtime(.6f);
                    break;
                case "city":
                    _field.Rig.Look(_field.Atlas.Find(with.Split(',')[0]), 0, float.Parse(with.Split(',')[1]), true);
                    yield return new WaitForSecondsRealtime(.8f);
                    break;
                case "tap":         // tap 이름: 전국 지도에서 그 도시나 길목을 누른다
                    yield return Click(_field.Rig.GetComponent<Camera>().WorldToScreenPoint(_field.Atlas.Find(with)));
                    yield return new WaitForSecondsRealtime(.3f);
                    break;
                case "plot":        // plot 도시,땅 번호
                    Vector3 lot = _field.Cities.Find(with.Split(',')[0], int.Parse(with.Split(',')[1]));
                    yield return Click(_field.Rig.GetComponent<Camera>().WorldToScreenPoint(lot));
                    break;
                case "pass":        // 보고 있는 전투는 그대로 두고 여러 턴 보낸다. 알리는 창이 뜨면 멈춘다
                    for (int i = 0; i < int.Parse(with) && !_field.Hud.Ended; i++)
                    {
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        Tidings news = _field.Cities.Pass();
                        Debug.Log($"[측정] {Battlefield.War.Turn}턴 {clock.ElapsedMilliseconds}ms, 남의 싸움 {Battlefield.War.Wars.Count}, 다가오는 부대 {string.Join(" ", Battlefield.War.Sightings.Where(s => s.Goal != null).Select(s => $"{s.FactionId}>{s.Goal.Id}:{s.Turns}"))}");
                        _field.Cities.Went(news);
                        yield return null;
                    }
                    _field.Desk?.Renew();
                    yield return null;
                    break;
                case "send":
                    MusterOrder order = Battlefield.War.Advise(with.Split(',')[0], with.Split(',')[1]);
                    string error = order == null ? "꾸릴 수 없다" : Battlefield.War.Send(order);
                    if (error != null) Debug.LogError($"[조작] {with}: {error}");
                    Debug.Log($"[보냄] {Battlefield.War.Armies.LastOrDefault()?.Officers[0].Name}");
                    _field.Armies.Refresh();
                    _field.Cities.Renew();
                    break;
                case "soak":        // 창이 뜨면 닫고 [진행]을 되풀이해 사람이 하는 대로 여러 턴 보낸다. ",fight"를 붙이면 새로 벌어진 싸움을 찾아가 본다
                    for (int until = Battlefield.War.Turn + int.Parse(with.Split(',')[0]); Battlefield.War.Turn < until && Battlefield.War.Ending == Ending.None;)
                    {
                        string close = new[] { "나중에", "계속하기", "나라로 돌아가기" }.FirstOrDefault(b => _field.Hud.Ended && _field.Hud.ButtonAt(b).HasValue);
                        if (close != null)
                        {
                            Debug.Log($"[측정] {Battlefield.War.Turn}턴 창을 닫음: {close}");
                            yield return Do("press", close);
                            yield return new WaitForSecondsRealtime(4);
                            _field = FindFirstObjectByType<Battlefield>();
                            if (close == "나중에" && with.EndsWith("fight"))
                            {
                                _field.Visit(Battlefield.War.Fronts.Last());
                                yield return new WaitForSecondsRealtime(4);
                                _field = FindFirstObjectByType<Battlefield>();
                            }
                        }
                        _field.Cities.Go();
                        yield return null;
                        while (_field.Desk != null && _field.Desk.Busy)
                        {
                            if (_field.Desk.Asking) _field.Desk.AnswerNaturally();
                            _field.Desk.Hurry = true;
                            yield return null;
                        }
                        yield return null;
                    }
                    break;
                case "doom":        // 한 판이 끝날 때까지 알리는 창 없이 보낸다
                    Tidings last = null;
                    for (int i = 0; i < int.Parse(with) && Battlefield.War.Ending == Ending.None; i++) last = _field.Cities.Pass();
                    Debug.Log($"[측정] {Battlefield.War.Turn}턴, {Battlefield.War.Ending}");
                    _field.Cities.Went(last);
                    yield return null;
                    break;
                case "until":       // 내 땅으로 오는 부대가 보일 때까지 보낸다
                    for (int i = 0; i < int.Parse(with) && !_field.Hud.Ended && Battlefield.War.Sightings.All(s => s.Goal == null); i++) yield return Do("pass", "1");
                    break;
                case "visit":
                    if (Battlefield.War.FrontAt(with) is Front front) _field.Visit(front);
                    else Debug.LogError($"[조작] 싸움이 없다: {with}");
                    yield return new WaitForSecondsRealtime(4);
                    break;
                case "charge":
                    _field.Desk.Charge();
                    break;
                case "threat":      // 다가오는 부대 하나의 표지판을 누른다
                    if (Battlefield.War.Sightings.FirstOrDefault(s => s.Goal != null) is Sighting coming) yield return Do("army", coming.Leader.Name);
                    else Debug.LogError("[조작] 다가오는 부대가 없다");
                    break;
                case "army":
                    Vector2 panel = _field.Armies.Find(with), whole = _field.Hud.Root.layout.size;
                    yield return Click(new Vector2(panel.x / whole.x * Screen.width, (1 - panel.y / whole.y) * Screen.height));
                    break;
                case "unit":
                    KnownUnit unit = _field.Desk.Find(with);
                    if (unit != null) yield return Click(OnScreen(unit.Coord));
                    else Debug.LogError($"[조작] 부대가 없다: {with}");
                    break;
                case "cell":
                    yield return Click(OnScreen(Cell(with)));
                    break;
                case "press":
                    Vector2? button = _field.Hud.ButtonAt(with);
                    if (button.HasValue) yield return Click(button.Value);
                    else Debug.LogError($"[조작] 단추가 없다: {with}");
                    break;
                case "key":
                    InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState((Key)Enum.Parse(typeof(Key), with)));
                    yield return new WaitForSecondsRealtime(.1f);
                    InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                    break;
                case "idle":
                    while (_field.Desk != null && _field.Desk.Busy && !_field.Desk.Asking) yield return null;
                    yield return new WaitForSecondsRealtime(.4f);
                    break;
                case "turn":
                    yield return Do("key", "Enter");
                    yield return Do("idle", "");
                    while (_field.Desk != null && _field.Desk.Asking)
                    {
                        yield return Do("key", with);
                        yield return null;
                        // 고를 수 없는 대응이면 장수의 뜻대로 한다.
                        if (_field.Desk.Asking) yield return Do("key", "Enter");
                        yield return Do("idle", "");
                    }
                    break;
                case "wait":
                    yield return new WaitForSecondsRealtime(float.Parse(with));
                    break;
                case "eye":
                    Vector2 at = new Vector2(float.Parse(with.Split(',')[0]) * Screen.width, float.Parse(with.Split(',')[1]) * Screen.height);
                    InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
                    yield return new WaitForSecondsRealtime(.1f);
                    Camera eye = _field.Rig.GetComponent<Camera>();
                    _field.Ground.Raycast(eye.ScreenPointToRay(at), out Vector3 seen);
                    Debug.Log($"[측정] 눈에서 땅까지 {(eye.transform.position - seen).magnitude:0.0}m, 그 자리의 땅 ({seen.x:0.00}, {seen.z:0.00})");
                    break;
                case "zoom":
                    float[] z = with.Split(',').Select(float.Parse).ToArray();
                    _field.Rig.Zoom(z[2], new Vector2(z[0] * Screen.width, z[1] * Screen.height));
                    yield return new WaitForSecondsRealtime(1.2f);
                    break;
                case "drag":
                    float[] d = with.Split(',').Select(float.Parse).ToArray();
                    yield return Drag(new Vector2(d[0] * Screen.width, d[1] * Screen.height), new Vector2(d[2] * Screen.width, d[3] * Screen.height));
                    break;
                case "fps":
                    yield return Measure(float.Parse(with));
                    break;
                case "film":        // film 이름,장수,간격,단추: 시간을 늦추고 단추를 누른 뒤 게임 속 간격(초)마다 이어 찍는다
                    string[] film = with.Split(',');
                    Time.timeScale = .15f;
                    if (film.Length > 3) yield return Do("press", film[3]);
                    for (int i = 0; i < int.Parse(film[1]); i++)
                    {
                        ScreenCapture.CaptureScreenshot(Value("-shot").Replace(".png", $"_{film[0]}{i:00}.png"));
                        yield return new WaitForSeconds(float.Parse(film[2]));
                    }
                    Time.timeScale = 1;
                    break;
                case "shot":
                    string path = Value("-shot");
                    ScreenCapture.CaptureScreenshot(with.Length > 0 ? path.Replace(".png", $"_{with}.png") : path);
                    yield return null;
                    yield return null;
                    break;
                default:
                    Debug.LogError($"[조작] 모르는 일: {what}");
                    break;
            }
        }

        private Vector2 OnScreen(HexCoord cell)
        {
            Vector3 at = Field.Center(cell);
            at.y = Mathf.Max(_field.Ground.Height(at.x, at.z), Ground.WaterLevel);
            return _field.Rig.GetComponent<Camera>().WorldToScreenPoint(at);
        }

        private static IEnumerator Click(Vector2 at)
        {
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
            yield return new WaitForSecondsRealtime(.12f);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return new WaitForSecondsRealtime(.08f);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
            yield return new WaitForSecondsRealtime(.25f);
        }

        private IEnumerator Drag(Vector2 from, Vector2 to)
        {
            Camera camera = _field.Rig.GetComponent<Camera>();
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = from });
            yield return new WaitForSecondsRealtime(.1f);
            _field.Ground.Raycast(camera.ScreenPointToRay(from), out Vector3 held);
            float worst = 0;
            for (int i = 0; i <= 30; i++)
            {
                Vector2 at = Vector2.Lerp(from, to, i / 30f);
                InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at }.WithButton(MouseButton.Left));
                yield return null;
                yield return new WaitForEndOfFrame();
                if (i > 2) worst = Mathf.Max(worst, ((Vector2)camera.WorldToScreenPoint(held) - at).magnitude);
            }
            Debug.Log($"[측정] 끌기 {(to - from).magnitude:0}픽셀, 잡은 땅이 마우스에서 가장 멀어진 거리 {worst:0.0}픽셀");
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = to });
            yield return new WaitForSecondsRealtime(.3f);
        }

        private IEnumerator Measure(float seconds)
        {
            var frames = new List<float>();
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime);
            }
            frames.Sort();
            Debug.Log($"[측정] {_field.Look}, 병사 {_field.Director?.Soldiers ?? 0} {Screen.width}x{Screen.height} " +
                      $"평균 {frames.Count / frames.Sum():0.0} FPS, 느린 1% {1 / frames[(int)(frames.Count * .99f)]:0.0} FPS");
        }
    }
}
