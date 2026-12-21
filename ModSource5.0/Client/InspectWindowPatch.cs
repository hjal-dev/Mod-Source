using System;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ModSource
{
    internal sealed class InspectWindowPatch : ModulePatch
    {
        private const string LabelName = "ModSourceLabel";

        private const float Padding = 10f;

        private const float LeftLimit = 0.25f;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemSpecificationPanel), nameof(ItemSpecificationPanel.Show));
        }

        [PatchPostfix]
        private static void Postfix(ItemSpecificationPanel __instance, ItemContext itemContext)
        {
            try
            {
                Apply(__instance, itemContext);
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] Inspect patch failed: " + ex);
            }
        }

        private static void Apply(ItemSpecificationPanel panel, ItemContext itemContext)
        {
            var labels = panel._itemLabels;
            if (labels == null || labels._previewPanel == null || labels._weightText == null)
            {
                return;
            }

            var item = itemContext != null ? itemContext.Item : null;
            var entry = item != null ? ModSourceClientDatabase.Lookup(item.TemplateId.ToString()) : null;

            if (ModSourcePlugin.DebugLogging.Value && item != null)
            {
                LogLookup(item, entry);
            }

            var text = item != null ? ModSourceClientDatabase.Label(entry) : null;
            var preview = labels._previewPanel.Rect();
            var label = GetOrCreateLabel(preview, labels._weightText);
            if (label == null)
            {
                return;
            }

            if (text == null)
            {
                label.gameObject.SetActive(false);
                return;
            }

            label.text = text;
            label.gameObject.SetActive(true);
            MatchWeightStyle(label, labels._weightText);

            var right = RightMargin(labels._weightText, preview);
            Layout(label, right, MasteringBaseline(panel, preview) ?? right);
        }

        private static void MatchWeightStyle(TMP_Text label, TMP_Text weight)
        {
            if (!weight.gameObject.activeInHierarchy)
            {
                return;
            }

            weight.ForceMeshUpdate(false, false);
            label.enableAutoSizing = false;
            label.fontSize = weight.fontSize;
            label.fontWeight = weight.fontWeight;
            label.fontStyle = weight.fontStyle;
            label.characterSpacing = weight.characterSpacing;
        }

        private static float RightMargin(TMP_Text weight, RectTransform preview)
        {
            if (!weight.gameObject.activeInHierarchy || string.IsNullOrEmpty(weight.text))
            {
                return Padding;
            }

            weight.ForceMeshUpdate(false, false);
            if (weight.textInfo == null || weight.textInfo.characterCount == 0)
            {
                return Padding;
            }

            var topRight = preview.InverseTransformPoint(weight.rectTransform.TransformPoint(weight.textBounds.max));
            var right = preview.rect.xMax - topRight.x;

            return right > 0f && right < 40f ? right : Padding;
        }

        private static float? MasteringBaseline(ItemSpecificationPanel panel, RectTransform preview)
        {
            var mastering = panel._masteringText;
            if (mastering == null || string.IsNullOrEmpty(mastering.text))
            {
                return null;
            }

            mastering.ForceMeshUpdate(true, false);
            var info = mastering.textInfo;
            if (info == null || info.characterCount == 0 || info.lineCount == 0)
            {
                return null;
            }

            var baseline = mastering.rectTransform.TransformPoint(new Vector3(0f, info.lineInfo[0].baseline, 0f));
            var height = preview.InverseTransformPoint(baseline).y - preview.rect.yMin;

            return height > 0f && height < 60f ? height : (float?)null;
        }

        private static TMP_Text GetOrCreateLabel(RectTransform preview, TMP_Text weightText)
        {
            if (preview == null)
            {
                return null;
            }

            var existing = preview.Find(LabelName);
            if (existing != null)
            {
                return existing.GetComponent<TMP_Text>();
            }

            var clone = UnityEngine.Object.Instantiate(weightText.gameObject, preview, false);
            clone.name = LabelName;

            for (var i = clone.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(clone.transform.GetChild(i).gameObject);
            }

            Il2CppUi.Ensure<LayoutElement>(clone).ignoreLayout = true;

            var fitter = clone.GetComponent<ContentSizeFitter>();
            if (fitter != null)
            {
                UnityEngine.Object.Destroy(fitter);
            }

            var tmp = clone.GetComponent<TMP_Text>();
            if (tmp == null)
            {
                UnityEngine.Object.Destroy(clone);
                return null;
            }

            tmp.richText = false;
            tmp.raycastTarget = false;
            tmp.alignment = TextAlignmentOptions.BottomRight;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;

            clone.transform.SetAsLastSibling();
            return tmp;
        }

        private static void Layout(TMP_Text label, float right, float baseline)
        {
            var rect = label.rectTransform;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;

            rect.pivot = new Vector2(1f, 0f);

            var height = Mathf.Max(label.preferredHeight, 18f);

            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.sizeDelta = new Vector2(label.preferredWidth, height);
            rect.anchoredPosition = Vector2.zero;
            label.ForceMeshUpdate(false, false);

            var offsetX = right;
            var offsetY = baseline;
            var info = label.textInfo;
            if (info != null && info.characterCount > 0 && info.lineCount > 0)
            {
                var box = rect.rect;
                offsetX = right - (box.xMax - label.textBounds.max.x);
                offsetY = baseline - (info.lineInfo[0].baseline - box.yMin);
            }

            rect.anchorMin = new Vector2(LeftLimit, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.sizeDelta = new Vector2(-offsetX, height);
            rect.anchoredPosition = new Vector2(-offsetX, offsetY);
        }

        internal static void LogLookup(Item item, ModSourceEntry entry)
        {
            var log = ModSourcePlugin.Log;
            log.LogInfo("[ModSource] Item:       " + item.Name);
            log.LogInfo("[ModSource] Template:   " + item.TemplateId);

            if (entry == null)
            {
                log.LogInfo(
                    ModSourceClientDatabase.Loaded
                        ? "[ModSource] Mod:        <vanilla>"
                        : "[ModSource] Mod:        <origin database not loaded>"
                );
                return;
            }

            if (string.IsNullOrEmpty(entry.ModName))
            {
                log.LogInfo("[ModSource] Mod:        <modded, origin could not be determined>");
                return;
            }

            log.LogInfo("[ModSource] Mod:        " + entry.ModName + " v" + entry.ModVersion);
            log.LogInfo("[ModSource] Mod GUID:   " + entry.ModGuid);
            log.LogInfo("[ModSource] Author:     " + entry.ModAuthor);
            log.LogInfo("[ModSource] Bundle:     " + (entry.BundleModName ?? "-"));
            log.LogInfo("[ModSource] Confidence: " + entry.Confidence + " (" + entry.Source + ")");
        }
    }
}
