using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>창을 옮겨 둔 자리. 가까운 모서리에서 잰 거리라서, 카드의 길이가 바뀌어도 그 모서리에 붙어 있다.</summary>
    public sealed class Spot
    {
        private readonly string _key;

        /// <summary>사용자가 옮겼는지. 아니면 정해진 자리에 뜬다.</summary>
        public bool Moved;
        public bool Right, Bottom;
        public float X, Y;

        /// <summary>가리면 안 되는 칸 ([진행]이 있는 곳). 창이 겹치면 비켜난다.</summary>
        public VisualElement Keep;

        /// <param name="key">옮긴 자리를 적어 둘 이름. 창의 종류마다 따로 기억한다.</param>
        public Spot(string key = "sam11.card") => _key = key;

        public static Spot Load(string key = "sam11.card")
        {
            string[] v = (CommandDesk.Remember ? PlayerPrefs.GetString(key, "") : "").Split(' ');
            return v.Length == 4 && float.TryParse(v[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) && float.TryParse(v[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
                ? new Spot(key) { Moved = true, Right = v[0] == "right", Bottom = v[1] == "bottom", X = x, Y = y } : new Spot(key);
        }

        public void Save()
        {
            if (CommandDesk.Remember) PlayerPrefs.SetString(_key, FormattableString.Invariant($"{(Right ? "right" : "left")} {(Bottom ? "bottom" : "top")} {X:0} {Y:0}"));
        }
    }

    /// <summary>전국 지도의 정보창. 끌어서 옮기고 접을 수 있다 (RQ-37, DC-45).</summary>
    public sealed class Pane
    {
        private const float Edge = 8, Gap = 16, Slack = 4;

        private readonly VisualElement _root, _list;
        private readonly Spot _spot;
        /// <summary>창의 내용을 만든다. 접었으면 참을 받는다. 닫혀 있으면 null</summary>
        private Func<bool, VisualElement> _draw;
        private VisualElement _body;
        private bool _folded, _dragging;
        private Vector2 _held, _pressed;

        public VisualElement Box { get; }

        /// <param name="spot">다른 정보창과 함께 쓰는 자리</param>
        /// <param name="list">왼쪽 목록. 옮기지 않은 창은 그 아래에 뜨고, 자리가 모자라면 그 옆에 뜬다.</param>
        public Pane(Hud hud, Spot spot, VisualElement list)
        {
            _root = hud.Root;
            _spot = spot;
            _list = list;
            Box = Hud.Box(_root, Gap, null, null, Gap);
            Box.RegisterCallback<GeometryChangedEvent>(_ => Place());
            _root.RegisterCallback<GeometryChangedEvent>(_ => Place());
            _list.RegisterCallback<GeometryChangedEvent>(_ => Place());
            Box.RegisterCallback<PointerDownEvent>(Hold);
            Box.RegisterCallback<PointerMoveEvent>(Drag);
            Box.RegisterCallback<PointerUpEvent>(Release);
            Box.RegisterCallback<PointerCaptureOutEvent>(_ => _dragging = false);
        }

        /// <param name="card">없으면 창을 닫는다.</param>
        /// <param name="open">새로 고른 것이라 접혀 있어도 편다.</param>
        public void Show(Card card, bool open) => Show(card == null ? null : folded => Hud.Build(card, folded), open);

        /// <param name="draw">내용을 만드는 일. 접었으면 참을 받는다. 없으면 창을 닫는다.</param>
        public void Show(Func<bool, VisualElement> draw, bool open)
        {
            _draw = draw;
            if (open) _folded = false;
            Draw();
        }

        public void Close() => Show((Card)null, true);

        /// <summary>창이 그 칸을 가리지 않게 한다.</summary>
        internal void KeepOff(VisualElement keep) => _spot.Keep = keep;

        public void Enable(bool enabled) => _body?.SetEnabled(enabled);

        private void Draw()
        {
            Box.Clear();
            _body = null;
            if (_draw == null) return;
            _body = _draw(_folded);
            _body.style.marginRight = 0;
            Box.Add(_body);
            VisualElement grip = Hud.Box(Box, null, 5, null, null);
            grip.pickingMode = PickingMode.Ignore;
            grip.style.left = Length.Percent(50);
            grip.style.width = 34;
            grip.style.height = 3;
            grip.style.translate = new Translate(Length.Percent(-50), 0);
            grip.style.backgroundColor = new Color(.74f, .68f, .58f, .45f);
            Button fold = Hud.Small(Box, _folded ? "펴기" : "접기", "정보창", () =>
            {
                _folded = !_folded;
                Draw();
            });
            fold.style.position = Position.Absolute;
            fold.style.top = 9;
            fold.style.right = 8;
        }

        // ── 끌기 ─────────────────────────────

        private void Hold(PointerDownEvent e)
        {
            if (e.button != 0) return;
            _pressed = e.position;
            _held = _pressed - Box.layout.position;
            _dragging = false;
            Box.CapturePointer(e.pointerId);
        }

        private void Drag(PointerMoveEvent e)
        {
            if (!Box.HasPointerCapture(e.pointerId)) return;
            Vector2 at = e.position;
            if (!_dragging && (at - _pressed).magnitude < Slack) return;
            _dragging = true;
            Vector2 size = Box.layout.size, all = _root.layout.size, corner = at - _held;
            corner.x = Mathf.Clamp(corner.x, Edge, Mathf.Max(Edge, all.x - size.x - Edge));
            corner.y = Mathf.Clamp(corner.y, Top, Mathf.Max(Top, all.y - size.y - Edge));
            _spot.Moved = true;
            _spot.Right = corner.x + size.x / 2 > all.x / 2;
            _spot.Bottom = corner.y + size.y / 2 > all.y / 2;
            _spot.X = _spot.Right ? all.x - corner.x - size.x : corner.x;
            _spot.Y = _spot.Bottom ? all.y - corner.y - size.y : corner.y;
            Place();
        }

        private void Release(PointerUpEvent e)
        {
            if (!Box.HasPointerCapture(e.pointerId)) return;
            if (_dragging) _spot.Save();
            Box.ReleasePointer(e.pointerId);
        }

        private static float Top => Hud.BarHeight + 6;

        /// <summary>자리에 놓는다. 화면 밖으로 나가거나 [진행] 칸과 겹치지 않게 한다.</summary>
        public void Place()
        {
            Vector2 size = Box.layout.size, all = _root.layout.size;
            if (!(size.x > 0 && size.y > 0 && all.x > 0)) return;
            bool right = _spot.Moved && _spot.Right, bottom = !_spot.Moved || _spot.Bottom;
            bool under = _list.layout.yMax + 6 <= all.y - Gap - size.y;
            float x = _spot.Moved ? _spot.X : under ? Gap : _list.layout.xMax + 14, y = _spot.Moved ? _spot.Y : Gap;
            x = Mathf.Clamp(x, Edge, Mathf.Max(Edge, all.x - size.x - Edge));
            float low = bottom ? Edge : Top, high = all.y - size.y - (bottom ? Top : Edge);
            y = Mathf.Min(Mathf.Max(y, low), Mathf.Max(high, 0));
            var at = new Rect(right ? all.x - x - size.x : x, bottom ? all.y - y - size.y : y, size.x, size.y);
            if (_spot.Keep != null && _spot.Keep.layout is Rect keep && at.Overlaps(keep))
            {
                // 위로 비킬 자리가 있고 그쪽이 가까우면 위로, 아니면 왼쪽으로 비킨다.
                float up = at.yMax - keep.y + Edge, aside = at.xMax - keep.x + Edge;
                if (at.y - up >= Top && up <= aside) y += bottom ? up : -up;
                else x += right ? aside : -aside;
            }
            Box.style.left = right ? StyleKeyword.Auto : x;
            Box.style.right = right ? x : StyleKeyword.Auto;
            Box.style.top = bottom ? StyleKeyword.Auto : y;
            Box.style.bottom = bottom ? y : StyleKeyword.Auto;
        }
    }
}
