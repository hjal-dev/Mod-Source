using System;
using System.Collections.Generic;
using System.Reflection;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ModSource
{
    internal static class OriginTab
    {
        private const string TabName = "ModSourceTab";
        private const string LabelName = "ModSourceTabLabel";

        private const float Gap = 2f;
        private const int PadX = 7;
        private const int PadY = 4;

        private static readonly List<string> Pending = new List<string>();

        public static void Begin(string text)
        {
            Pending.Add(text);
        }

        public static void End()
        {
            if (Pending.Count > 0)
            {
                Pending.RemoveAt(Pending.Count - 1);
            }
        }

        public static void OnSimpleTooltipShown(SimpleTooltip tooltip)
        {
            Show(tooltip, Pending.Count > 0 ? Pending[Pending.Count - 1] : null);
        }

        public static void Show(Tooltip tooltip, string text)
        {
            var box = tooltip != null ? tooltip._mainTransform : null;
            if (box == null && tooltip != null)
            {
                box = tooltip.transform.TryCast<RectTransform>();
            }

            if (box == null)
            {
                return;
            }

            var existing = box.Find(TabName);

            if (string.IsNullOrEmpty(text))
            {
                if (existing != null)
                {
                    existing.gameObject.SetActive(false);
                }

                return;
            }

            var tab = existing != null ? existing.TryCast<RectTransform>() : Create(box);
            if (tab == null)
            {
                return;
            }

            var label = FindLabel(tab);
            if (label != null)
            {
                label.text = text;
                label.ForceMeshUpdate(false, false);
            }

            tab.gameObject.SetActive(true);
            tab.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(tab);

            if (ModSourcePlugin.DebugLogging.Value && tooltip.TryCast<SimpleTooltip>() == null)
            {
                var corners = Il2CppUi.WorldCorners(box);
                ModSourcePlugin.Log.LogInfo("[ModSource] Tab on " + Il2CppUi.Path(box) + " active " + box.gameObject.activeInHierarchy + " size " + box.rect.size + " corners " + corners[0] + " " + corners[2]);
            }
        }

        private static RectTransform Create(RectTransform parentBox)
        {
            var template = ItemUiContext.Instance != null ? ItemUiContext.Instance.Tooltip : null;
            var source = template != null ? template._mainTransform : null;
            if (source == null)
            {
                return null;
            }

            var labelPath = template._label != null ? RelativePath(template._label.transform, source) : null;

            var holder = new GameObject("ModSourceTabHolder");
            holder.SetActive(false);

            try
            {
                var copy = UnityEngine.Object.Instantiate(source.gameObject, holder.transform, false);
                copy.name = TabName;

                var nested = Il2CppUi.FindDeep(copy.transform, TabName);
                while (nested != null)
                {
                    UnityEngine.Object.DestroyImmediate(nested.gameObject);
                    nested = Il2CppUi.FindDeep(copy.transform, TabName);
                }

                foreach (var behaviour in copy.GetComponentsInChildren<UIElement>(true))
                {
                    UnityEngine.Object.DestroyImmediate(behaviour);
                }

                var originalSize = 0f;
                var label = labelPath != null ? copy.transform.Find(labelPath) : null;
                var labelText = label != null ? label.GetComponent<TMP_Text>() : copy.GetComponentInChildren<TMP_Text>(true);

                foreach (var other in copy.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (labelText == null || other.Pointer != labelText.Pointer)
                    {
                        other.gameObject.SetActive(false);
                    }
                }

                if (labelText != null)
                {
                    labelText.gameObject.name = LabelName;
                    labelText.gameObject.SetActive(true);
                    labelText.richText = false;
                    labelText.textWrappingMode = TextWrappingModes.NoWrap;
                    labelText.raycastTarget = false;
                    originalSize = labelText.fontSize;
                    labelText.enableAutoSizing = false;
                    labelText.margin = Vector4.zero;
                }

                Compact(copy.transform, originalSize);

                foreach (var graphic in copy.GetComponentsInChildren<Graphic>(true))
                {
                    graphic.raycastTarget = false;
                }

                foreach (var graphic in copy.GetComponentsInChildren<MaskableGraphic>(true))
                {
                    graphic.maskable = false;
                }

                foreach (var group in copy.GetComponentsInChildren<CanvasGroup>(true))
                {
                    group.alpha = 1f;
                    group.blocksRaycasts = false;
                    group.interactable = false;
                }

                var element = Il2CppUi.Ensure<LayoutElement>(copy);
                element.preferredWidth = -1f;
                element.ignoreLayout = true;

                var fitter = Il2CppUi.Ensure<ContentSizeFitter>(copy);
                fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                var rect = copy.Rect();
                rect.SetParent(parentBox, false);
                rect.localScale = Vector3.one;
                rect.localRotation = Quaternion.identity;

                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 0f);
                rect.anchoredPosition = new Vector2(0f, Gap);

                return rect;
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
            }
        }

        private static void Compact(Transform root, float originalSize)
        {
            var details = new List<string>();
            foreach (var group in root.GetComponentsInChildren<HorizontalOrVerticalLayoutGroup>(true))
            {
                var padding = group.padding;
                details.Add(Il2CppUi.Path(group.transform) + " pad " + padding.left + "/" + padding.right + "/" + padding.top + "/" + padding.bottom + " spacing " + group.spacing);
                if (padding.left > 0 || padding.right > 0 || padding.top > 0 || padding.bottom > 0)
                {
                    group.padding = new RectOffset(PadX, PadX, PadY, PadY);
                }
            }

            if (ModSourcePlugin.DebugLogging.Value)
            {
                ModSourcePlugin.Log.LogInfo("[ModSource] Tooltip tab layout: " + (details.Count == 0 ? "no layout groups" : string.Join("; ", details)) + "; label size " + originalSize);
            }
        }

        private static TMP_Text FindLabel(RectTransform tab)
        {
            var named = tab.Find(LabelName) ?? Il2CppUi.FindDeep(tab, LabelName);
            return named != null ? named.GetComponent<TMP_Text>() : tab.GetComponentInChildren<TMP_Text>(true);
        }

        private static string RelativePath(Transform child, Transform root)
        {
            var parts = new List<string>();
            var current = child;
            while (current != null && current.Pointer != root.Pointer)
            {
                parts.Insert(0, current.name);
                current = current.parent;
            }

            return current != null && parts.Count > 0 ? string.Join("/", parts) : null;
        }
    }

    internal static class ItemTooltipLine
    {
        public static string ForItem(GridItemView view)
        {
            var item = view != null ? view.Item : null;
            if (item == null || !view.Examined)
            {
                return null;
            }

            return ModSourceClientDatabase.Label(ModSourceClientDatabase.Lookup(item.TemplateId.ToString()));
        }

        public static string ForOffer(TradingItemView view)
        {
            var item = view != null ? view.Item : null;
            if (item == null || !view.Examined)
            {
                return null;
            }

            return OriginText.Offer(
                ModSourceClientDatabase.Lookup(item.TemplateId.ToString()),
                ModSourceClientDatabase.LookupAssort(item.Id.ToString()),
                ModSourceClientDatabase.ShowLowConfidence
            );
        }

        public static void Begin(Func<string> text, string where)
        {
            string value = null;
            try
            {
                value = text();
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] " + where + " tooltip failed: " + ex.Message);
            }

            OriginTab.Begin(value);
        }
    }

    internal sealed class SimpleTooltipShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(SimpleTooltip), nameof(SimpleTooltip.Show));
        }

        [PatchPostfix]
        private static void Postfix(SimpleTooltip __instance)
        {
            try
            {
                OriginTab.OnSimpleTooltipShown(__instance);
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] Origin tab failed: " + ex.Message);
            }
        }
    }

    internal sealed class GridItemTooltipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridItemView), nameof(GridItemView.ShowTooltip));
        }

        [PatchPrefix]
        private static void Prefix(GridItemView __instance)
        {
            ItemTooltipLine.Begin(() => ItemTooltipLine.ForItem(__instance), "Item");
        }

        [PatchFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            OriginTab.End();
            return __exception;
        }
    }

    internal sealed class GridItemHoverPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridItemView), nameof(GridItemView.OnHoverStart));
        }

        [PatchPrefix]
        private static void Prefix(GridItemView __instance)
        {
            ItemTooltipLine.Begin(() => ItemTooltipLine.ForItem(__instance), "Item");
        }

        [PatchFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            OriginTab.End();
            return __exception;
        }
    }

    internal sealed class TradingItemTooltipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingItemView), nameof(TradingItemView.ShowTooltip));
        }

        [PatchPrefix]
        private static void Prefix(TradingItemView __instance)
        {
            ItemTooltipLine.Begin(() => ItemTooltipLine.ForOffer(__instance), "Trader");
        }

        [PatchFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            OriginTab.End();
            return __exception;
        }
    }
}
