using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CraftingBook
{
    internal static class BookUi
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        public static RectTransform Place(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static void Fill(RectTransform rect, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        public static Image Image(RectTransform rect, Color color, Image template = null, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            if (template)
            {
                image.sprite = template.sprite;
                image.type = template.type;
                image.pixelsPerUnitMultiplier = template.pixelsPerUnitMultiplier;
            }

            return image;
        }

        public static void Icon(RectTransform rect, Sprite sprite)
        {
            if (!sprite)
                return;

            var image = Image(rect, Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
        }

        public static Button Button(RectTransform rect, Image target, Action click)
        {
            var button = rect.gameObject.AddComponent<Button>();
            target.raycastTarget = true;
            button.targetGraphic = target;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(1.0f, 0.84f, 0.57f),
                pressedColor = new Color(0.86f, 0.67f, 0.42f),
                selectedColor = Color.white,
                disabledColor = new Color(0.68f, 0.66f, 0.64f),
                colorMultiplier = 1.0f,
                fadeDuration = 0.08f
            };
            button.onClick.AddListener(() => click());
            return button;
        }

        public static TextMeshProUGUI Label(RectTransform rect, TMP_Text template, string text, float size,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, bool wrap = false)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = template.font;
            label.fontSharedMaterial = template.fontSharedMaterial;
            label.fontStyle = template.fontStyle;
            label.color = template.color;
            label.fontSize = size;
            label.alignment = alignment;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        public static void Clear(RectTransform parent)
        {
            foreach (Transform child in parent)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }

        public static Texture2D LoadBookTexture()
        {
            using (var stream = typeof(BookUi).Assembly.GetManifestResourceStream("CraftingBook.assets.book.png"))
            {
                var bytes = new byte[stream.Length];
                using (var reader = new System.IO.BinaryReader(stream))
                    bytes = reader.ReadBytes(bytes.Length);

                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                // Bind the byte[] overload on Unity versions that also expose ReadOnlySpan<byte>.
                var load = typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) });
                load.Invoke(null, new object[] { texture, bytes, true });
                return texture;
            }
        }
    }

    internal sealed class BookScroll
    {
        public RectTransform Root { get; }
        public RectTransform Content { get; }
        public float Width { get; }

        private readonly ScrollRect scroll;
        private readonly Image hitArea;
        private readonly Scrollbar scrollbar;

        public BookScroll(RectTransform root, float width, bool showScrollbar, float scrollSensitivity)
        {
            Root = root;
            Width = width - (showScrollbar ? 24 : 12);
            var viewport = BookUi.Rect("Viewport", root);
            BookUi.Fill(viewport, 6, 6, showScrollbar ? 18 : 6, 6);
            viewport.gameObject.AddComponent<RectMask2D>();
            hitArea = BookUi.Image(viewport, Color.clear, raycast: true);

            Content = BookUi.Rect("Content", viewport);
            Content.anchorMin = new Vector2(0, 1);
            Content.anchorMax = new Vector2(1, 1);
            Content.pivot = new Vector2(0, 1);
            Content.anchoredPosition = Vector2.zero;
            Content.sizeDelta = Vector2.zero;

            scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.content = Content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = scrollSensitivity;

            if (showScrollbar)
            {
                var track = BookUi.Rect("Scrollbar", root);
                track.anchorMin = new Vector2(1, 0);
                track.anchorMax = Vector2.one;
                track.offsetMin = new Vector2(-14, 7);
                track.offsetMax = new Vector2(-6, -7);
                BookUi.Image(track, new Color(0.1f, 0.065f, 0.038f, 0.78f), raycast: true);
                var slidingArea = BookUi.Rect("Sliding area", track);
                BookUi.Fill(slidingArea, 1, 1, 1, 1);
                var handle = BookUi.Rect("Thumb", slidingArea);
                BookUi.Fill(handle);
                var thumb = BookUi.Image(handle, new Color(0.72f, 0.49f, 0.27f, 0.9f), raycast: true);

                scrollbar = track.gameObject.AddComponent<Scrollbar>();
                scrollbar.handleRect = handle;
                scrollbar.targetGraphic = thumb;
                scrollbar.direction = Scrollbar.Direction.BottomToTop;
                scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
                scroll.verticalScrollbar = scrollbar;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
        }

        public void SetHeight(float height, bool reset = true)
        {
            Content.sizeDelta = new Vector2(0, height);
            if (reset)
            {
                scroll.StopMovement();
                Content.anchoredPosition = Vector2.zero;
            }
        }

        public void EnableInput(bool enabled)
        {
            if (hitArea.raycastTarget == enabled)
                return;

            hitArea.raycastTarget = enabled;
            if (scrollbar)
                scrollbar.interactable = enabled;
            if (!enabled)
                scroll.StopMovement();
        }
    }
}
