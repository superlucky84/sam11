using System.Collections.Generic;
using Sam11.Core;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>지형을 가리지 않는 얇은 정보 표시 (DC-25)</summary>
    public sealed class Hud
    {
        private static readonly Color Ink = new Color(.055f, .045f, .038f, .84f), Paper = new Color(.95f, .91f, .82f), Dim = new Color(.74f, .68f, .58f);

        private const float BarHeight = 34;

        private sealed class Plate
        {
            public VisualElement Box, Detail;
            public System.Func<Vector3> At;
        }

        private readonly VisualElement _root, _plates, _card;
        private readonly Label _fps, _title, _line1, _line2, _hint;
        private readonly Image _face;
        private readonly List<Plate> _list = new List<Plate>();

        public Hud(UIDocument document, string heading, string date)
        {
            _root = document.rootVisualElement;
            _root.style.unityFontDefinition = new StyleFontDefinition(KoreanFont());
            _root.style.color = Paper;
            _plates = Box(_root, 0, 0, 0, 0);
            _plates.pickingMode = PickingMode.Ignore;

            VisualElement bar = Box(_root, 0, 0, 0, null);
            bar.style.height = BarHeight;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.paddingLeft = bar.style.paddingRight = 16;
            bar.style.backgroundColor = Ink;
            Text(bar, heading, 17, Paper, true).style.marginRight = 16;
            Text(bar, date, 13, Dim).style.flexGrow = 1;
            _fps = Text(bar, "", 12, Dim);

            _card = Box(_root, 16, null, null, 16);
            _card.style.flexDirection = FlexDirection.Row;
            _card.style.backgroundColor = Ink;
            _card.style.display = DisplayStyle.None;
            _face = new Image { scaleMode = ScaleMode.ScaleAndCrop };
            _face.style.width = _face.style.height = 104;
            _card.Add(_face);
            var words = new VisualElement();
            words.style.paddingLeft = 14;
            words.style.paddingRight = 18;
            words.style.justifyContent = Justify.Center;
            words.style.minWidth = 220;
            _card.Add(words);
            _title = Text(words, "", 20, Paper, true);
            _line1 = Text(words, "", 13, Paper);
            _line2 = Text(words, "", 13, Dim);

            _hint = Text(_root, "끌기·WASD 이동   휠 확대   오른쪽 끌기·Q E 회전   눌러서 고르기", 12, Paper);
            _hint.style.position = Position.Absolute;
            _hint.style.right = 16;
            _hint.style.bottom = 14;
            _hint.style.backgroundColor = Ink;
            _hint.style.paddingLeft = _hint.style.paddingRight = 10;
            _hint.style.paddingTop = _hint.style.paddingBottom = 5;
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

        private static VisualElement Box(VisualElement parent, float? left, float? top, float? right, float? bottom)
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

        private static Label Text(VisualElement parent, string text, int size, Color color, bool bold = false)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = color;
            label.style.marginBottom = label.style.marginTop = label.style.marginLeft = label.style.marginRight = 0;
            label.style.paddingLeft = label.style.paddingRight = 0;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            parent.Add(label);
            return label;
        }

        public void AddPlate(string name, string detail, Color color, Texture2D face, System.Func<Vector3> at)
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
            if (face != null)
            {
                var image = new Image { image = face, scaleMode = ScaleMode.ScaleAndCrop };
                image.style.width = image.style.height = 28;
                box.Add(image);
            }
            var words = new VisualElement();
            words.style.marginLeft = 6;
            box.Add(words);
            Text(words, name, face == null ? 15 : 12, Paper, true);
            _list.Add(new Plate { Box = box, Detail = Text(words, detail, 11, Dim), At = at });
        }

        public void ShowCard(Texture2D face, string title, string line1, string line2)
        {
            _card.style.display = title == null ? DisplayStyle.None : DisplayStyle.Flex;
            _face.style.display = face == null ? DisplayStyle.None : DisplayStyle.Flex;
            _face.image = face;
            _title.text = title ?? "";
            _line1.text = line1 ?? "";
            _line2.text = line2 ?? "";
        }

        public void SetStatus(string text) => _fps.text = text;

        public void Update(Camera camera)
        {
            foreach (Plate plate in _list)
            {
                Vector3 world = plate.At();
                Vector3 view = camera.WorldToViewportPoint(world);
                bool seen = view.z > 0 && view.x > -.05f && view.x < 1.05f && view.y > 0 && view.y < 1.18f;
                plate.Box.style.display = seen ? DisplayStyle.Flex : DisplayStyle.None;
                if (!seen) continue;
                Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(_root.panel, world, camera);
                // 멀리서는 이름만 남겨 겹치지 않게 하고, 위쪽 막대 뒤로 숨지 않게 한다.
                plate.Detail.style.display = view.z < 205 ? DisplayStyle.Flex : DisplayStyle.None;
                plate.Box.style.left = Mathf.Round(p.x);
                plate.Box.style.top = Mathf.Max(Mathf.Round(p.y), BarHeight + 6 + plate.Box.resolvedStyle.height);
            }
        }
    }
}
