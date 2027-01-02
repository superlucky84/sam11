using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>카드나 진행 칸에 놓는 단추</summary>
    public sealed class Choice
    {
        public string Text;
        public Action Do;
        /// <summary>누를 수 없으면 그 이유</summary>
        public string Blocked;
        public bool Chosen, Strong;
    }

    /// <summary>화면 아래에 놓는 정보 카드</summary>
    public sealed class Card
    {
        public Texture2D Face;
        public string Title;
        public Color Accent;
        public List<string> Lines = new List<string>();
        /// <summary>부대 전체의 능력. 크게 보여 준다.</summary>
        public List<(string Name, string Value)> Powers = new List<(string, string)>();
        /// <summary>주장과 부장. 얼굴 옆에 이름과 능력을 적는다.</summary>
        public List<(Texture2D Face, string Name, string Text)> Officers = new List<(Texture2D, string, string)>();
        /// <summary>표보다 먼저 고르는 목록. 두 칸씩 늘어놓는다.</summary>
        public List<(string Label, List<Entry> Entries)> Lists = new List<(string, List<Entry>)>();
        /// <summary>표보다 먼저 고르는 단추 줄. 고르는 대로 표가 바뀐다.</summary>
        public List<(string Label, List<Choice> Choices)> Ways = new List<(string, List<Choice>)>();
        /// <summary>결과를 미리 보여 주는 표. 첫 줄은 칸의 이름이다.</summary>
        public List<string[]> Table = new List<string[]>();
        /// <summary>표의 칸 너비. 없으면 공격 결과의 너비를 쓴다.</summary>
        public float[] Widths;
        /// <summary>명령의 결과를 미리 보여 주는 줄</summary>
        public List<string> Forecast = new List<string>();
        /// <summary>단추 줄. Label이 있으면 앞에 적는다.</summary>
        public List<(string Label, List<Choice> Choices)> Rows = new List<(string, List<Choice>)>();
    }

    /// <summary>공격받았을 때 고르는 대응 하나</summary>
    public sealed class Reply
    {
        public string Title, About, Chance, Damage, After;
        /// <summary>전법에 맞으면 생기는 일. 없으면 null</summary>
        public string Effect;
        /// <summary>주장이 스스로 고를 대응이면 붙이는 말</summary>
        public string Tag;
        /// <summary>고를 수 없으면 그 이유</summary>
        public string Blocked;
        public Color Risk;
        public Action Do;
    }

    /// <summary>왼쪽 목록의 한 줄 (RQ-32)</summary>
    public sealed class Entry
    {
        public Texture2D Face;
        public string Name, Text, Tag;
        public Color Accent, TagColor;
        /// <summary>이번 턴에 할 일을 마쳐 흐리게 보인다.</summary>
        public bool Done;
        public bool Chosen;
        /// <summary>이름 옆에 붙는 보급 표시</summary>
        public Supply Supply;
        public Action Do;
    }

    /// <summary>부대와 성 위에 뜨는 이름표</summary>
    public sealed class Plate
    {
        internal VisualElement Box, Bar;
        internal Image Face;
        internal Label Name, Detail, Tag, Store;
        internal Func<Vector3> At;

        /// <summary>주인의 색. 나라의 색이 서로 비슷해도 헷갈리지 않게 적의 것은 바탕을 붉게 한다.</summary>
        public void Own(Color color, bool foe)
        {
            Box.style.backgroundColor = foe ? new Color(.27f, .055f, .045f, .92f) : Hud.Ink;
            Box.style.borderLeftColor = color;
            Bar.style.backgroundColor = color;
        }

        public void Show(string detail, float ratio, string tag, Color tagColor)
        {
            Detail.text = detail;
            Bar.style.width = Length.Percent(Mathf.Clamp01(ratio) * 100);
            Mark(tag, tagColor);
        }

        /// <summary>보급이 이어졌으면 초록, 끊겼으면 붉게 보인다 (규칙서 RL-461).</summary>
        public void Supplied(Supply supply) => Hud.Mark(Store, supply);

        /// <summary>이름 옆에 붙이는 짧은 표시. null이면 지운다.</summary>
        public void Mark(string tag, Color color)
        {
            Tag.text = tag ?? "";
            Tag.style.color = color;
        }
    }

    /// <summary>지형을 가리지 않는 얇은 정보 표시 (DC-25)</summary>
    public sealed class Hud
    {
        public static readonly Color Ink = new Color(.055f, .045f, .038f, .91f), Paper = new Color(.95f, .91f, .82f), Dim = new Color(.74f, .68f, .58f),
            Gold = new Color(.96f, .76f, .36f), Red = new Color(1f, .48f, .38f), Green = new Color(.52f, .92f, .68f), Blue = new Color(.55f, .78f, 1f);

        /// <summary>이름표가 비쳐 읽기 어려워지지 않게 카드는 더 짙게 한다.</summary>
        internal static readonly Color Thick = new Color(.055f, .045f, .038f, .985f);

        internal const float BarHeight = 34;
        private const int LogLines = 9;
        private const string LogKey = "sam11.log";
        /// <summary>장면을 다시 열어도 이어지는 기록</summary>
        private static readonly List<(string Text, Color Color)> Told = new List<(string, Color)>();
        /// <summary>기록을 다음 장면까지 남길지. 연습 전투의 기록은 남기지 않는다.</summary>
        internal bool Lasting = true;
        /// <summary>카드 안 목록의 한 칸 너비</summary>
        private const float ItemWidth = 204;
        /// <summary>공격 결과 표의 칸 너비</summary>
        private static readonly float[] Columns = { 96, 50, 46, 104, 92 };

        private sealed class Pop
        {
            public Label Label;
            public Vector3 At;
            public float Born;
        }

        private readonly VisualElement _root, _plates, _air, _cards, _turn, _turnRows, _modes, _log, _lines, _ask, _roster;
        private readonly Label _date, _goal, _fps, _notice;
        private readonly Button _go;
        private readonly Dictionary<string, Plate> _list = new Dictionary<string, Plate>();
        private readonly List<Pop> _pops = new List<Pop>();
        private float _noticeUntil;
        /// <summary>기록을 접어 마지막 한 줄만 보이는지</summary>
        private bool _brief;
        private Button _foldLog;
        private readonly Button _look;
        private readonly Brushwork _brush;

        internal VisualElement Root => _root;

        /// <summary>전국 지도의 정보창들이 함께 쓰는 자리</summary>
        internal Spot CardSpot { get; } = Spot.Load();

        /// <param name="zoom">확대 단추를 누르면 부른다. 양수면 가까이</param>
        /// <param name="map">전국 지도 단추를 누르면 부른다.</param>
        /// <param name="brush">화풍 단추로 바꾸는 것</param>
        public Hud(UIDocument document, string heading, Action<float> zoom, Action map, Brushwork brush)
        {
            _root = document.rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _root.style.unityFontDefinition = new StyleFontDefinition(KoreanFont());
            _root.style.color = Paper;
            _plates = Box(_root, 0, 0, 0, 0);
            _plates.pickingMode = PickingMode.Ignore;
            _air = Box(_root, 0, 0, 0, 0);
            _air.pickingMode = PickingMode.Ignore;

            VisualElement bar = Box(_root, 0, 0, 0, null);
            bar.style.height = BarHeight;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.paddingLeft = bar.style.paddingRight = 16;
            bar.style.backgroundColor = Ink;
            Text(bar, heading, 17, Paper, true).style.marginRight = 16;
            _date = Text(bar, "", 14, Gold, true);
            _date.style.marginRight = 16;
            _goal = Text(bar, "", 13, Dim);
            _goal.style.flexGrow = 1;
            _fps = Text(bar, "", 12, Dim);
            _fps.style.marginRight = 12;
            _look = Press(bar, new Choice { Do = brush.Next });
            _brush = brush;
            Press(bar, new Choice { Text = "전국 지도 (M)", Do = map });
            Press(bar, new Choice { Text = "축소 −", Do = () => zoom(-.35f) });
            Press(bar, new Choice { Text = "확대 +", Do = () => zoom(.35f) }).style.marginRight = 0;

            _cards = Box(_root, 16, null, null, 16);
            _cards.pickingMode = PickingMode.Ignore;
            _cards.style.flexDirection = FlexDirection.Row;
            _cards.style.alignItems = Align.FlexEnd;

            _roster = Box(_root, 16, BarHeight + 10, null, null);
            _roster.style.width = 196;
            _roster.style.backgroundColor = Ink;
            Pad(_roster, 6, 6);

            _log = Box(_root, null, BarHeight + 10, 16, null);
            _log.pickingMode = PickingMode.Ignore;
            _log.style.flexDirection = FlexDirection.Row;
            _log.style.alignItems = Align.FlexStart;
            _lines = new VisualElement { pickingMode = PickingMode.Ignore };
            _lines.style.width = 380;
            _lines.style.alignItems = Align.FlexEnd;
            _log.Add(_lines);
            _brief = CommandDesk.Remember && PlayerPrefs.GetInt(LogKey, 0) == 1;
            _foldLog = Small(_log, "", "기록", () =>
            {
                _brief = !_brief;
                if (CommandDesk.Remember) PlayerPrefs.SetInt(LogKey, _brief ? 1 : 0);
                ShowLog();
            });
            _foldLog.style.marginLeft = 5;
            foreach ((string text, Color color) in Told) Write(text, color);
            ShowLog();

            _turn = Box(_root, null, null, 16, 16);
            _turn.style.width = 330;
            _turn.style.backgroundColor = Thick;
            Pad(_turn, 12, 10);
            _turnRows = new VisualElement();
            _turn.Add(_turnRows);
            _modes = new VisualElement();
            _turn.Add(_modes);
            _go = new Button();
            Dress(_go, true);
            _go.style.marginTop = 8;
            _go.style.marginRight = 0;
            _go.style.fontSize = 17;
            _go.style.height = 38;
            _turn.Add(_go);

            VisualElement middle = Box(_root, 0, null, 0, 16);
            middle.pickingMode = PickingMode.Ignore;
            middle.style.alignItems = Align.Center;
            _ask = new VisualElement();
            _ask.style.backgroundColor = Thick;
            _ask.style.borderTopWidth = 2;
            _ask.style.borderTopColor = Red;
            _ask.style.display = DisplayStyle.None;
            Pad(_ask, 16, 12);
            middle.Add(_ask);

            _notice = Text(_root, "", 15, Paper);
            _notice.style.position = Position.Absolute;
            _notice.style.left = Length.Percent(50);
            _notice.style.top = BarHeight + 16;
            _notice.style.translate = new Translate(Length.Percent(-50), 0);
            _notice.style.backgroundColor = Ink;
            _notice.pickingMode = PickingMode.Ignore;
            Pad(_notice, 14, 7);
            _notice.style.display = DisplayStyle.None;
        }

        /// <summary>개발 중에는 컴퓨터에 있는 한글 글꼴을 쓴다. 출시 전에 배포가 허락된 글꼴을 넣는다.</summary>
        private static FontAsset KoreanFont()
        {
            foreach (string name in new[] { "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR" })
            {
                FontAsset font = FontAsset.CreateFontAsset(name, "Regular");
                if (font != null) return font;
            }
            return null;
        }

        // ── 만드는 도구 ─────────────────────────────

        internal static VisualElement Box(VisualElement parent, float? left, float? top, float? right, float? bottom)
        {
            var box = new VisualElement();
            box.style.position = Position.Absolute;
            if (left.HasValue) box.style.left = left.Value;
            if (top.HasValue) box.style.top = top.Value;
            if (right.HasValue) box.style.right = right.Value;
            if (bottom.HasValue) box.style.bottom = bottom.Value;
            parent.Add(box);
            return box;
        }

        internal static void Pad(VisualElement box, float x, float y)
        {
            box.style.paddingLeft = box.style.paddingRight = x;
            box.style.paddingTop = box.style.paddingBottom = y;
        }

        internal static Label Text(VisualElement parent, string text, int size, Color color, bool bold = false)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = color;
            label.style.marginBottom = label.style.marginTop = label.style.marginLeft = label.style.marginRight = 0;
            label.style.paddingLeft = label.style.paddingRight = 0;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            parent.Add(label);
            return label;
        }

        /// <summary>보급 표시 (규칙서 RL-461). 색만으로 가리지 않게 글도 다르게 쓴다.</summary>
        internal static Label SupplyMark(VisualElement parent, Supply supply)
        {
            Label mark = Text(parent, "", 9, Paper, true);
            mark.style.marginLeft = 5;
            mark.style.paddingLeft = mark.style.paddingRight = 4;
            mark.style.borderTopLeftRadius = mark.style.borderTopRightRadius = mark.style.borderBottomLeftRadius = mark.style.borderBottomRightRadius = 3;
            Mark(mark, supply);
            return mark;
        }

        internal static void Mark(Label mark, Supply supply)
        {
            mark.style.display = supply == Supply.None ? DisplayStyle.None : DisplayStyle.Flex;
            mark.text = supply == Supply.Cut ? "보급 끊김" : "보급";
            mark.style.color = supply == Supply.Cut ? new Color(1, .88f, .84f) : new Color(.86f, 1, .90f);
            mark.style.backgroundColor = supply == Supply.Cut ? new Color(.74f, .13f, .10f) : new Color(.10f, .46f, .24f);
        }

        internal static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            parent.Add(row);
            return row;
        }

        internal static void Dress(Button button, bool strong, bool chosen = false)
        {
            Color fill = strong ? new Color(.62f, .20f, .13f, .95f) : chosen ? new Color(.52f, .40f, .18f, .95f) : new Color(.20f, .17f, .14f, .95f);
            button.focusable = false;
            button.style.backgroundColor = fill;
            button.style.color = Paper;
            button.style.fontSize = 13;
            button.style.marginLeft = button.style.marginTop = button.style.marginBottom = 0;
            button.style.marginRight = 6;
            Pad(button, 10, 5);
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1;
            Color edge = Color.Lerp(fill, Gold, chosen || strong ? .55f : .22f);
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = edge;
            button.style.borderTopLeftRadius = button.style.borderTopRightRadius = button.style.borderBottomLeftRadius = button.style.borderBottomRightRadius = 3;
            button.RegisterCallback<PointerEnterEvent>(_ => button.style.backgroundColor = Color.Lerp(fill, Paper, .18f));
            button.RegisterCallback<PointerLeaveEvent>(_ => button.style.backgroundColor = fill);
        }

        internal static Button Press(VisualElement parent, Choice choice)
        {
            var button = new Button(choice.Do) { text = choice.Text };
            Dress(button, choice.Strong, choice.Chosen);
            button.SetEnabled(choice.Blocked == null);
            parent.Add(button);
            return button;
        }

        /// <summary>창이나 기록을 접는 작은 단추</summary>
        /// <param name="what">무엇을 접는지. 시험에서 단추를 찾는 이름이 된다.</param>
        internal static Button Small(VisualElement parent, string text, string what, Action act)
        {
            var button = new Button(act) { text = text, name = what };
            Dress(button, false);
            button.style.fontSize = 11;
            button.style.marginRight = 0;
            button.style.flexShrink = 0;
            Pad(button, 6, 1);
            parent.Add(button);
            return button;
        }

        // ── 이름표 ─────────────────────────────

        /// <summary>이름표의 초상화 크기. 멀리서 볼 때와 가까이서 볼 때</summary>
        private const float FaceFar = 34, FaceNear = 76;
        /// <summary>초상화에서 얼굴이 있는 자리 (왼쪽 아래가 0). 48장의 구도가 거의 같다.</summary>
        private static readonly Rect FaceOnly = new Rect(.225f, .38f, .55f, .55f);

        /// <param name="whole">상반신을 모두 보이는지. 작은 자리에는 얼굴만 잘라 넣어야 알아볼 수 있다.</param>
        internal static Image Portrait(VisualElement parent, Texture2D picture, float size, bool whole = false)
        {
            var image = new Image { image = picture, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            if (!whole) image.uv = FaceOnly;
            image.style.width = image.style.height = size;
            image.style.flexShrink = 0;
            parent.Add(image);
            return image;
        }

        public Plate AddPlate(string id, string name, Color color, Texture2D face, Func<Vector3> at)
        {
            VisualElement box = Box(_plates, 0, 0, null, null);
            box.pickingMode = PickingMode.Ignore;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.backgroundColor = Ink;
            box.style.borderLeftWidth = 3;
            box.style.borderLeftColor = color;
            box.style.paddingRight = 7;
            box.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            Image image = null;
            if (face != null)
            {
                image = Portrait(box, face, FaceFar);
            }
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.marginLeft = 6;
            box.Add(words);
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            words.Add(top);
            var plate = new Plate { Box = box, At = at, Face = image, Name = Text(top, name, face == null ? 15 : 12, Paper, true), Store = SupplyMark(top, Supply.None), Tag = Text(top, "", 10, Gold, true) };
            plate.Tag.style.marginLeft = 6;
            plate.Detail = Text(words, "", 11, Dim);
            plate.Bar = Box(box, 0, null, null, 0);
            plate.Bar.pickingMode = PickingMode.Ignore;
            plate.Bar.style.height = 2;
            plate.Bar.style.backgroundColor = color;
            return _list[id] = plate;
        }

        public void RemovePlate(string id)
        {
            if (!_list.TryGetValue(id, out Plate plate)) return;
            plate.Box.RemoveFromHierarchy();
            _list.Remove(id);
        }

        /// <summary>마우스가 놓인 이름표의 부대나 성. 없으면 null</summary>
        public string PlateAt(Vector2 screen)
        {
            Vector2 p = ToPanel(screen);
            return _list.Where(x => x.Value.Box.resolvedStyle.display != DisplayStyle.None && x.Value.Box.worldBound.Contains(p))
                .Select(x => x.Key).LastOrDefault();
        }

        internal Vector2 ToPanel(Vector2 screen) =>
            RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screen.x, Screen.height - screen.y));

        /// <summary>단추나 카드 위인지. 그럴 때는 지도를 조작하지 않는다.</summary>
        public bool Covers(Vector2 screen) => _root.panel.Pick(ToPanel(screen)) != null;

        // ── 카드와 진행 칸 ─────────────────────────────

        /// <summary>전투에 쓰는 표시를 보이거나 감춘다. 전국 지도를 볼 때 감춘다. 소식은 어디서나 보인다.</summary>
        public void ShowBattle(bool shown)
        {
            foreach (VisualElement part in new[] { _plates, _cards, _turn, _roster })
                part.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>카드와 막대에 가리지 않는 곳 (화면 비율, 아래가 0)</summary>
        public Rect FreeArea()
        {
            float left = _cards.childCount == 0 ? 0 : _cards.worldBound.xMax / _root.layout.width;
            return Rect.MinMaxRect(Mathf.Min(left + .05f, .8f), .28f, .95f, .88f);
        }

        public void ShowCards(params Card[] cards)
        {
            _cards.Clear();
            foreach (Card card in cards.Where(c => c != null)) _cards.Add(Build(card));
        }

        /// <param name="folded">접었으면 이름과 주요 수치만 그린다.</param>
        internal static VisualElement Build(Card card, bool folded = false)
        {
            var box = new VisualElement();
            box.style.backgroundColor = Thick;
            box.style.marginRight = 10;
            box.style.minWidth = 260;
            box.style.maxWidth = 440;
            box.style.borderTopWidth = 2;
            box.style.borderTopColor = card.Accent;
            Pad(box, 12, 10);
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            box.Add(head);
            if (card.Face != null && !folded)
            {
                Portrait(head, card.Face, 84, true).style.marginRight = 12;
            }
            var words = new VisualElement();
            words.style.flexShrink = 1;
            words.style.justifyContent = Justify.Center;
            head.Add(words);
            Text(words, card.Title, 19, Paper, true).style.marginBottom = 3;
            if (card.Powers.Count > 0)
            {
                VisualElement powers = Row(words);
                powers.style.marginBottom = 3;
                foreach ((string name, string value) in card.Powers)
                {
                    Text(powers, name, 12, Dim).style.marginRight = 4;
                    Text(powers, value, 19, Gold, true).style.marginRight = 12;
                }
            }
            if (folded) return box;
            foreach (string line in card.Lines)
            {
                Label label = Text(words, line, 13, line.StartsWith("→") ? Green : Paper);
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.marginBottom = 1;
            }
            foreach ((Texture2D face, string name, string text) in card.Officers)
            {
                VisualElement row = Row(box);
                row.style.marginTop = 5;
                Portrait(row, face, 30).style.marginRight = 8;
                Text(row, name, 12, Paper, true).style.width = 78;
                Text(row, text, 12, Dim);
            }
            foreach ((string name, List<Entry> entries) in card.Lists)
            {
                Label label = Text(box, name, 12, Dim);
                label.style.marginTop = 8;
                label.style.marginBottom = 3;
                label.style.whiteSpace = WhiteSpace.Normal;
                VisualElement grid = Row(box);
                grid.style.flexWrap = Wrap.Wrap;
                grid.style.width = 2 * ItemWidth + 8;
                for (int i = 0; i < entries.Count; i++)
                {
                    Button item = Item(entries[i]);
                    item.style.width = ItemWidth;
                    item.style.marginRight = i % 2 == 0 ? 4 : 0;
                    item.style.marginBottom = 4;
                    grid.Add(item);
                }
            }
            foreach ((string name, List<Choice> choices) in card.Ways) AddRow(box, name, choices);
            if (card.Forecast.Count + card.Table.Count > 0)
            {
                var ahead = new VisualElement();
                ahead.style.marginTop = 8;
                ahead.style.backgroundColor = new Color(1, .9f, .7f, .07f);
                Pad(ahead, 9, 6);
                box.Add(ahead);
                foreach (string[] line in card.Table)
                {
                    VisualElement row = Row(ahead);
                    row.style.marginBottom = 2;
                    for (int i = 0; i < line.Length; i++)
                    {
                        bool heading = line == card.Table[0];
                        Label cell = Text(row, line[i], heading ? 11 : 13, heading ? Dim : i == 2 ? Gold : Paper, i == 2 && !heading);
                        cell.style.width = (card.Widths ?? Columns)[i];
                    }
                }
                foreach (string line in card.Forecast)
                {
                    Label label = Text(ahead, line, card.Table.Count > 0 ? 12 : 14, card.Table.Count > 0 ? Dim : Paper);
                    label.style.whiteSpace = WhiteSpace.Normal;
                    label.style.marginBottom = 2;
                }
            }
            foreach ((string name, List<Choice> choices) in card.Rows) AddRow(box, name, choices);
            return box;
        }

        internal static void AddRow(VisualElement box, string name, List<Choice> choices)
        {
            if (name != null)
            {
                Label label = Text(box, name, 12, Dim);
                label.style.marginTop = 8;
                label.style.marginBottom = 3;
                label.style.whiteSpace = WhiteSpace.Normal;
            }
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginTop = name == null ? 8 : 0;
            box.Add(row);
            foreach (Choice choice in choices) Press(row, choice).style.marginBottom = 4;
            foreach (string why in choices.Where(c => !string.IsNullOrEmpty(c.Blocked)).Select(c => $"{c.Text}: {c.Blocked}"))
                Text(box, why, 11, Dim).style.marginTop = 1;
        }

        /// <summary>왼쪽 목록. 마친 것은 흐리게 보인다 (RQ-32).</summary>
        public void ShowRoster(IEnumerable<Choice> tabs, IEnumerable<Entry> entries)
        {
            _roster.Clear();
            VisualElement head = Row(_roster);
            head.style.marginBottom = 5;
            foreach (Choice tab in tabs) Press(head, tab);
            foreach (Entry entry in entries) _roster.Add(Item(entry));
        }

        /// <summary>목록의 한 줄</summary>
        internal static Button Item(Entry entry)
        {
            var row = new Button(entry.Do) { name = entry.Name };
            Dress(row, false, entry.Chosen);
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginRight = 0;
            row.style.marginBottom = 2;
            row.style.borderLeftWidth = 3;
            row.style.borderLeftColor = entry.Accent;
            row.style.opacity = entry.Done ? .42f : 1;
            Pad(row, 5, 1);
            if (entry.Face != null)
            {
                Portrait(row, entry.Face, 34).style.marginRight = 7;
            }
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.flexGrow = 1;
            words.style.alignItems = Align.FlexStart;
            row.Add(words);
            VisualElement top = Row(words);
            top.pickingMode = PickingMode.Ignore;
            Text(top, entry.Name, 13, Paper, true);
            SupplyMark(top, entry.Supply);
            if (entry.Tag != null) Text(top, entry.Tag, 10, entry.TagColor, true).style.marginLeft = 6;
            Text(words, entry.Text, 11, entry.Chosen ? Paper : Dim).style.marginTop = -5;
            return row;
        }

        /// <summary>공격받은 부대의 대응을 묻는다 (규칙서 RL-209).</summary>
        public void Ask(string title, string text, IEnumerable<Reply> replies, IEnumerable<Choice> others)
        {
            _ask.Clear();
            _ask.style.display = DisplayStyle.Flex;
            Text(_ask, title, 19, Paper, true).style.alignSelf = Align.Center;
            Label about = Text(_ask, text, 12, Dim);
            about.style.alignSelf = Align.Center;
            about.style.marginBottom = 10;
            VisualElement row = Row(_ask);
            row.style.alignItems = Align.Stretch;
            foreach (Reply reply in replies)
            {
                var button = new Button(reply.Do) { name = reply.Title };
                Dress(button, false);
                if (reply.Tag != null)
                    button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = Gold;
                button.SetEnabled(reply.Blocked == null);
                button.style.width = 190;
                button.style.alignItems = Align.Center;
                Pad(button, 10, 9);
                row.Add(button);
                Text(button, reply.Title, 16, Paper, true).style.marginBottom = 2;
                Text(button, reply.About, 12, Dim).style.marginBottom = 6;
                if (reply.Blocked != null) Text(button, reply.Blocked, 12, Dim);
                else
                {
                    Text(button, reply.Chance, 20, reply.Risk, true);
                    Text(button, reply.Damage, 13, Paper).style.marginBottom = 4;
                    Text(button, reply.After, 13, Green);
                    if (reply.Effect != null)
                    {
                        Label effect = Text(button, reply.Effect, 12, Gold);
                        effect.style.whiteSpace = WhiteSpace.Normal;
                        effect.style.unityTextAlign = TextAnchor.UpperCenter;
                        effect.style.marginTop = 3;
                    }
                }
                if (reply.Tag != null) Text(button, reply.Tag, 11, Gold).style.marginTop = 5;
            }
            row[row.childCount - 1].style.marginRight = 0;
            VisualElement last = Row(_ask);
            last.style.marginTop = 10;
            last.style.justifyContent = Justify.Center;
            foreach (Choice choice in others) Press(last, choice);
        }

        public void CloseAsk() => _ask.style.display = DisplayStyle.None;

        /// <param name="rows">부대 이름과 하려는 일, 누르면 할 일</param>
        /// <param name="modes">공격받으면 대응을 누가 고를지 (규칙서 RL-224)</param>
        public void ShowTurn(string heading, IEnumerable<(string Name, string Text, Color Color, Action Do)> rows, List<Choice> modes, string button, Action go)
        {
            _turnRows.Clear();
            _modes.Clear();
            if (modes.Count > 0) AddRow(_modes, "공격받으면 대응은", modes);
            Rows(_turnRows, heading, rows);
            _go.text = button;
            _go.clickable = new Clickable(go);
        }

        /// <summary>진행 칸의 제목과, 누가 무엇을 하는지 적은 줄</summary>
        internal static void Rows(VisualElement box, string heading, IEnumerable<(string Name, string Text, Color Color, Action Do)> rows)
        {
            Text(box, heading, 13, Gold, true).style.marginBottom = 4;
            foreach ((string name, string text, Color color, Action act) in rows)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.marginBottom = 2;
                Label who = Text(row, name, 12, color, true);
                who.style.width = 62;
                who.style.flexShrink = 0;
                Label what = Text(row, text, 12, Paper);
                what.style.whiteSpace = WhiteSpace.Normal;
                what.style.flexShrink = 1;
                if (act != null) row.RegisterCallback<ClickEvent>(_ => act());
                box.Add(row);
            }
        }

        public void ShowDate(string date, string goal)
        {
            _date.text = date;
            _goal.text = goal;
        }

        // ── 알림 ─────────────────────────────

        public void Log(string text, Color? color = null)
        {
            if (Lasting) Told.Add((text, color ?? Paper));
            if (Told.Count > LogLines) Told.RemoveAt(0);
            Write(text, color ?? Paper);
            ShowLog();
        }

        /// <summary>처음부터 다시 할 때 지난 판의 기록을 지운다.</summary>
        public static void Forget() => Told.Clear();

        private void Write(string text, Color color)
        {
            Label line = Text(_lines, text, 12, color);
            line.style.backgroundColor = Ink;
            line.style.overflow = Overflow.Hidden;
            line.style.textOverflow = TextOverflow.Ellipsis;
            line.style.marginBottom = 2;
            line.style.maxWidth = Length.Percent(100);
            Pad(line, 8, 3);
            while (_lines.childCount > LogLines) _lines.RemoveAt(0);
        }

        /// <summary>접었으면 마지막 줄만, 폈으면 모두 보인다. 접어도 기록은 쌓인다.</summary>
        private void ShowLog()
        {
            _foldLog.text = _brief ? "펴기" : "접기";
            for (int i = 0, count = _lines.childCount; i < count; i++)
            {
                IStyle line = _lines[i].style;
                line.display = _brief && i < count - 1 ? DisplayStyle.None : DisplayStyle.Flex;
                line.whiteSpace = _brief ? WhiteSpace.NoWrap : WhiteSpace.Normal;
                line.opacity = Mathf.Lerp(.66f, 1, (i + 1f) / count);
            }
        }

        public void Notice(string text)
        {
            _notice.text = text;
            _notice.style.display = DisplayStyle.Flex;
            _noticeUntil = Time.unscaledTime + 2.6f;
        }

        /// <summary>땅 위의 한 곳에서 떠오르는 글자</summary>
        public void Rise(Vector3 at, string text, Color color, int size = 22)
        {
            Label label = Text(_air, text, size, color, true);
            label.style.position = Position.Absolute;
            label.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            label.style.textShadow = new TextShadow { color = new Color(0, 0, 0, .9f), offset = new Vector2(1, 2), blurRadius = 3 };
            _pops.Add(new Pop { Label = label, At = at, Born = Time.time });
        }

        /// <summary>끝을 알리는 창이 떠 있는지</summary>
        public bool Ended { get; private set; }

        /// <param name="choices">누르면 이 창이 닫히고 그 일을 한다.</param>
        public void ShowEnd(string title, string text, params Choice[] choices)
        {
            Ended = true;
            VisualElement veil = Box(_root, 0, 0, 0, 0);
            veil.style.alignItems = Align.Center;
            veil.style.justifyContent = Justify.Center;
            veil.style.backgroundColor = new Color(.03f, .02f, .02f, .45f);
            var box = new VisualElement();
            box.style.backgroundColor = Thick;
            box.style.alignItems = Align.Center;
            Pad(box, 46, 28);
            veil.Add(box);
            Text(box, title, 40, Gold, true).style.marginBottom = 10;
            Label about = Text(box, text, 16, Paper);
            about.style.marginBottom = 20;
            about.style.unityTextAlign = TextAnchor.UpperCenter;
            VisualElement row = Row(box);
            foreach (Choice choice in choices)
            {
                Action act = choice.Do;
                choice.Do = () =>
                {
                    veil.RemoveFromHierarchy();
                    Ended = false;
                    act();
                };
                Press(row, choice).style.fontSize = 17;
            }
        }

        public void SetStatus(string text) => _fps.text = text;

        // ── 따라 움직이기 ─────────────────────────────

        public void Update(Camera camera)
        {
            _look.text = $"화풍: {_brush.Name} (V)";
            if (_notice.resolvedStyle.display != DisplayStyle.None && Time.unscaledTime > _noticeUntil) _notice.style.display = DisplayStyle.None;
            foreach (Plate plate in _list.Values)
            {
                if (!Follow(camera, plate.Box, plate.At(), out float depth, out Vector2 p)) continue;
                // 멀리서는 이름만 남겨 겹치지 않게 하고, 위쪽 막대 뒤로 숨지 않게 한다.
                plate.Detail.style.display = depth < 205 ? DisplayStyle.Flex : DisplayStyle.None;
                // 다가갈수록 초상화를 크게 보인다.
                if (plate.Face != null)
                    plate.Face.style.width = plate.Face.style.height = Mathf.Round(Mathf.Lerp(FaceNear, FaceFar, Mathf.InverseLerp(45, 125, depth)));
                plate.Box.style.top = Mathf.Max(Mathf.Round(p.y), BarHeight + 6 + plate.Box.resolvedStyle.height);
            }
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                Pop pop = _pops[i];
                float age = (Time.time - pop.Born) / 1.7f;
                if (age >= 1)
                {
                    pop.Label.RemoveFromHierarchy();
                    _pops.RemoveAt(i);
                    continue;
                }
                if (!Follow(camera, pop.Label, pop.At, out _, out Vector2 p)) continue;
                // 이름표 위에서 떠오른다.
                pop.Label.style.top = p.y - 44 - 46 * (1 - (1 - age) * (1 - age));
                pop.Label.style.opacity = Mathf.Clamp01((1 - age) * 2.5f);
            }
        }

        internal bool Follow(Camera camera, VisualElement box, Vector3 world, out float depth, out Vector2 p)
        {
            Vector3 view = camera.WorldToViewportPoint(world);
            depth = view.z;
            p = default;
            bool seen = view.z > 0 && view.x > -.05f && view.x < 1.05f && view.y > 0 && view.y < 1.18f;
            box.style.display = seen ? DisplayStyle.Flex : DisplayStyle.None;
            if (!seen) return false;
            p = RuntimePanelUtils.CameraTransformWorldToPanel(_root.panel, world, camera);
            box.style.left = Mathf.Round(p.x);
            return true;
        }

        /// <summary>시험에서 단추를 누를 자리를 찾는다. 화면 좌표이며 없으면 null</summary>
        public Vector2? ButtonAt(string text)
        {
            bool Shown(VisualElement e) => e == null || e.resolvedStyle.display != DisplayStyle.None && Shown(e.hierarchy.parent);
            Button button = _root.Query<Button>().ToList().OrderByDescending(b => b.text == text)
                .FirstOrDefault(b => (b.text.StartsWith(text) || b.name.StartsWith(text)) && b.enabledInHierarchy && Shown(b));
            if (button == null) return null;
            Vector2 p = button.worldBound.center, size = _root.layout.size;
            return new Vector2(p.x / size.x * Screen.width, (1 - p.y / size.y) * Screen.height);
        }
    }
}
