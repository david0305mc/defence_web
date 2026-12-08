using System;
using UnityEngine;
using UnityEngine.UI;

namespace DefenceWeb.Game.UI
{
    /// <summary>코드로 uGUI 요소를 만드는 도우미(2단계 임시 UI용). 한글은 기기 글꼴로 표시한다.</summary>
    public static class UiFactory
    {
        private static Font _font;

        public static readonly Color Panel = new Color(.97f, .96f, .9f, .92f);
        public static readonly Color Ink = new Color(.18f, .23f, .17f);
        public static readonly Color ButtonColor = new Color(.86f, .88f, .78f, 1);
        public static readonly Color Primary = new Color(.24f, .38f, .26f, 1);
        public static readonly Color Disabled = new Color(.78f, .78f, .74f, .8f);

        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                // 기기에 있는 한글 글꼴을 순서대로 찾는다(Windows·macOS·iOS·Android).
                _font = Font.CreateDynamicFontFromOSFont(new[]
                {
                    "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "AppleSDGothicNeo-Regular", "Noto Sans CJK KR",
                    "NotoSansCJK-Regular", "Noto Sans KR", "NanumGothic", "Droid Sans Fallback", "Arial",
                }, 28);
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Anchor(this RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image MakeImage(string name, Transform parent, Color color)
        {
            var rt = Rect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static Text MakeLabel(string name, Transform parent, string text, int size = 22, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
        {
            var rt = Rect(name, parent);
            var label = rt.gameObject.AddComponent<Text>();
            label.font = Font;
            label.fontSize = size;
            label.alignment = align;
            label.color = color ?? Ink;
            label.text = text;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        public static Button MakeButton(string name, Transform parent, string text, Action onClick, int size = 20, Color? color = null)
        {
            var image = MakeImage(name, parent, color ?? ButtonColor);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());
            var label = MakeLabel("Label", image.transform, text, size, TextAnchor.MiddleCenter, color.HasValue && color.Value == Primary ? Color.white : Ink);
            var lrt = label.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(4, 2);
            lrt.offsetMax = new Vector2(-4, -2);
            return button;
        }

        public static void SetText(this Button button, string text)
        {
            var label = button.GetComponentInChildren<Text>();
            if (label != null && label.text != text) label.text = text;
        }

        public static HorizontalLayoutGroup Row(RectTransform rt, float spacing = 6)
        {
            var layout = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childForceExpandHeight = true;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.padding = new RectOffset(6, 6, 6, 6);
            return layout;
        }

        public static VerticalLayoutGroup Column(RectTransform rt, float spacing = 6)
        {
            var layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.padding = new RectOffset(8, 8, 8, 8);
            return layout;
        }

        public static LayoutElement Height(this Component c, float height)
        {
            var e = c.gameObject.GetComponent<LayoutElement>();
            if (e == null) e = c.gameObject.AddComponent<LayoutElement>();
            e.preferredHeight = height;
            e.minHeight = height;
            return e;
        }
    }
}
