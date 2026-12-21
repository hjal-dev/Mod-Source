using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ModSource
{
    public sealed class HoverHighlight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const string OverlayName = "ModSourceHoverHighlight";
        private static readonly Color OverlayColor = new Color(1f, 1f, 1f, 0.2f);
        private static readonly Color HoverTextColor = new Color(198f / 255f, 198f / 255f, 182f / 255f, 1f);

        private GameObject _overlay;
        private TMP_Text _text;
        private Color _textColor;
        private bool _brightened;

        public HoverHighlight(IntPtr pointer) : base(pointer)
        {
        }

        public static void Attach(GameObject target, bool highlight)
        {
            if (target == null || target.GetComponent<HoverHighlight>() != null)
            {
                return;
            }

            if (highlight)
            {
                var overlay = Il2CppUi.NewUiObject(OverlayName);
                var rect = overlay.Rect();
                rect.SetParent(target.transform, false);
                rect.SetSiblingIndex(TextSiblingIndex(target.transform));
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;

                var image = overlay.AddComponent<Image>();
                image.color = OverlayColor;
                image.raycastTarget = false;

                overlay.AddComponent<LayoutElement>().ignoreLayout = true;
                overlay.SetActive(false);
            }

            target.AddComponent<HoverHighlight>();
        }

        private static int TextSiblingIndex(Transform root)
        {
            var text = root.GetComponentInChildren<TMP_Text>(true);
            if (text == null)
            {
                return 0;
            }

            var node = text.transform;
            while (node.parent != null && node.parent.Pointer != root.Pointer)
            {
                node = node.parent;
            }

            return node.parent != null ? node.GetSiblingIndex() : 0;
        }

        private void Awake()
        {
            var overlay = transform.Find(OverlayName);
            _overlay = overlay != null ? overlay.gameObject : null;
            _text = _overlay != null ? GetComponentInChildren<TMP_Text>(true) : null;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            SetHovered(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetHovered(false);
        }

        private void OnDisable()
        {
            SetHovered(false);
        }

        private void SetHovered(bool hovered)
        {
            if (_overlay != null)
            {
                _overlay.SetActive(hovered);
            }

            if (_text != null && hovered != _brightened)
            {
                if (hovered)
                {
                    _textColor = _text.color;
                    _text.color = HoverTextColor;
                }
                else
                {
                    _text.color = _textColor;
                }

                _brightened = hovered;
            }

            foreach (var marquee in GetComponentsInChildren<MarqueeText>(true))
            {
                marquee.SetHovered(hovered);
            }
        }
    }
}
