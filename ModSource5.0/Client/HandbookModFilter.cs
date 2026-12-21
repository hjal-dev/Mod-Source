using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EFT.HandBook;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ModSource
{
    internal sealed class ModFilterOption
    {
        public string Label;
        public HashSet<string> Ids;
    }

    public sealed class HandbookModFilter : MonoBehaviour
    {
        private const string ObjectName = "ModSourceModFilter";
        private const string AllLabel = "All mods";
        private const string WishlistId = "Wishlist";
        private const float Margin = 12f;
        private const float MinWidth = 120f;
        private const float MinHeight = 20f;
        private const float MaxHeight = 40f;
        private const float FallbackHeight = 28f;
        private const float ListHeight = 320f;

        public static bool Available = true;

        private readonly List<ModFilterOption> _options = new List<ModFilterOption>();

        private HandbookCategoriesPanel _panel;
        private DropDownBox _dropdown;
        private RectTransform _tree;
        private float _height;
        private Il2CppSystem.Action _unsubscribe;

        public HandbookModFilter(IntPtr pointer) : base(pointer)
        {
        }

        internal static HandbookModFilter Current { get; private set; }

        internal HashSet<string> ActiveIds { get; private set; }

        public static void Attach(HandbookCategoriesPanel panel)
        {
            if (panel == null || !Available)
            {
                return;
            }

            var filter = panel.GetComponent<HandbookModFilter>();
            if (filter == null)
            {
                filter = panel.gameObject.AddComponent<HandbookModFilter>();
            }

            filter._panel = panel;
            Current = filter;

            if (!filter.EnsureDropdown())
            {
                return;
            }

            filter.Refresh();
        }

        public static bool IsActiveFor(BrowseCategoriesPanel panel)
        {
            var filter = Current;
            return filter != null && filter.ActiveIds != null && filter._panel != null && panel != null
                && filter._panel.Pointer == panel.Pointer;
        }

        public static bool IsModItem(HandbookNode node, HashSet<string> ids)
        {
            return node != null && node.Data != null && node.Data.Type == ENodeType.Item && ids.Contains(TemplateId(node));
        }

        public bool WasReset()
        {
            foreach (var pair in _panel.FilteredNodes)
            {
                var node = pair.Value;
                HandbookNode original;
                if (node != null && _panel.Nodes.TryGetValue(node.Id, out original) && original != null && original.Pointer == node.Pointer)
                {
                    return true;
                }
            }

            return false;
        }

        public void Apply()
        {
            _panel.FilterHandler();

            if (ActiveIds == null)
            {
                _panel.FilteredNodes.AddRange(_panel.Nodes.Cast<Il2CppSystem.Collections.Generic.IDictionary<string, HandbookNode>>());
            }
            else
            {
                var roots = new List<HandbookNode>();
                foreach (var pair in _panel.Nodes)
                {
                    roots.Add(pair.Value);
                }

                foreach (var root in roots)
                {
                    if (root == null || root.Id == WishlistId)
                    {
                        continue;
                    }

                    var pruned = Prune(root, root.Parent, ActiveIds);
                    if (pruned != null)
                    {
                        _panel.FilteredNodes.Add(pruned.Id, pruned);
                    }
                }
            }

            var viewList = _panel.ViewList;
            if (viewList != null)
            {
                viewList.OrderViewList();
            }
        }

        private void Refresh()
        {
            _options.Clear();
            _options.Add(new ModFilterOption { Label = AllLabel });

            var byGuid = new Dictionary<string, ModFilterOption>(StringComparer.OrdinalIgnoreCase);
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var scanned = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var node in Flatten(_panel.Nodes))
            {
                if (node.Data == null || node.Data.Type != ENodeType.Item)
                {
                    continue;
                }

                scanned++;
                var id = TemplateId(node);
                seen.Add(id);
                var entry = ModSourceClientDatabase.Lookup(id);
                if (!ModSourceClientDatabase.IsShown(entry))
                {
                    continue;
                }

                ModFilterOption option;
                if (!byGuid.TryGetValue(entry.ModGuid, out option))
                {
                    option = new ModFilterOption { Ids = new HashSet<string>() };
                    byGuid[entry.ModGuid] = option;
                    names[entry.ModGuid] = entry.ModName;
                }

                option.Ids.Add(id);
            }

            foreach (var pair in byGuid.OrderBy(p => names[p.Key], StringComparer.OrdinalIgnoreCase))
            {
                pair.Value.Label = names[pair.Key] + " (" + pair.Value.Ids.Count + ")";
                _options.Add(pair.Value);
            }

            ActiveIds = null;

            var labels = new Il2CppSystem.Collections.Generic.List<string>();
            foreach (var option in _options)
            {
                labels.Add(option.Label);
            }

            _dropdown.Show(labels.Cast<Il2CppSystem.Collections.Generic.IEnumerable<string>>(), null);
            _dropdown.UpdateValue(0, false, new Il2CppSystem.Nullable<int>(), new Il2CppSystem.Nullable<int>(), false);
            _dropdown.Interactable = _options.Count > 1;
            _dropdown.gameObject.SetActive(true);
            _dropdown.ToggleMenu(false);
            _dropdown.SetPanelState(false);
            Normalize(_dropdown);

            if (ModSourcePlugin.DebugLogging.Value)
            {
                var missing = ModSourceClientDatabase.Groups().SelectMany(g => g.TemplateIds).Where(id => !seen.Contains(id)).ToList();
                ModSourcePlugin.Log.LogInfo("[ModSource] Handbook filter options: " + (_options.Count - 1) + " mods from " + scanned + " handbook items. Mod items not in the handbook: " + (missing.Count == 0 ? "none" : string.Join(", ", missing)));
            }
        }

        private static void Normalize(DropDownBox dropdown)
        {
            foreach (var group in dropdown.GetComponentsInChildren<CanvasGroup>(true))
            {
                group.alpha = 1f;
                group.interactable = true;
                group.blocksRaycasts = true;
            }

            foreach (var animator in dropdown.GetComponentsInChildren<Animator>(true))
            {
                animator.enabled = false;
            }

            if (dropdown.OpenPanel != null)
            {
                dropdown.OpenPanel.gameObject.SetActive(false);
            }
        }

        private void OnSelected(int index)
        {
            try
            {
                if (index < 0 || index >= _options.Count || _panel == null)
                {
                    return;
                }

                Current = this;
                ActiveIds = _options[index].Ids;

                if (ModSourcePlugin.DebugLogging.Value)
                {
                    ModSourcePlugin.Log.LogInfo("[ModSource] Handbook filter: " + _options[index].Label);
                }

                var search = _panel.SearchInputField != null ? _panel.SearchInputField.text : null;
                if (!string.IsNullOrEmpty(search) && search.Length >= 3 && !search.StartsWith("#"))
                {
                    HandbookFilterPatch.Watch(_panel, _panel.Filter(search));
                    return;
                }

                Apply();
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] Handbook mod filter failed: " + ex);
            }
        }

        private bool EnsureDropdown()
        {
            if (_dropdown != null && _tree != null)
            {
                return true;
            }

            var template = FindTemplate();
            var scroll = _panel.CategoryViewsContainer != null ? _panel.CategoryViewsContainer.GetComponentInParent<ScrollRect>() : null;
            var screen = _panel.GetComponentInParent<HandbookScreen>();
            var host = screen != null ? screen.Rect() : (_panel.transform.parent != null ? _panel.transform.parent.TryCast<RectTransform>() : null);

            if (template == null || scroll == null || host == null)
            {
                ModSourcePlugin.Log.LogWarning(
                    "[ModSource] Could not set up the handbook mod filter; it is disabled. template=" + (template != null)
                        + " scroll=" + (scroll != null) + " host=" + (host != null)
                );
                return false;
            }

            if (ModSourcePlugin.DebugLogging.Value)
            {
                ModSourcePlugin.Log.LogInfo("[ModSource] Handbook filter host: " + Il2CppUi.Path(host) + ", template: " + Il2CppUi.Path(template.transform));
            }

            var templateHeight = template.Rect().rect.height;
            _height = templateHeight >= MinHeight && templateHeight <= MaxHeight ? templateHeight : FallbackHeight;
            _tree = scroll.Rect();

            var copy = Instantiate(template.gameObject, host, false);
            copy.name = ObjectName;
            copy.SetActive(false);

            Il2CppUi.Ensure<LayoutElement>(copy).ignoreLayout = true;

            _dropdown = copy.GetComponent<DropDownBox>();
            _dropdown._maxVisibleHeight = Mathf.Max(_dropdown._maxVisibleHeight, ListHeight);
            _unsubscribe = _dropdown.OnValueChanged.Subscribe((Action<int>)OnSelected);

            MarqueeText.Attach(_dropdown._currentValueText);
            var elementText = _dropdown._elementTemplate != null ? _dropdown._elementTemplate.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            if (elementText != null)
            {
                MarqueeText.Attach(elementText);
            }

            if (_dropdown._elementTemplate != null)
            {
                HoverHighlight.Attach(_dropdown._elementTemplate.gameObject, true);
            }

            HoverHighlight.Attach(copy, false);

            copy.transform.SetAsLastSibling();
            Sync();
            return true;
        }

        public void CloseMenu()
        {
            if (_dropdown != null && _dropdown.CurrentState)
            {
                _dropdown.ToggleMenu(false);
            }
        }

        private void OnDisable()
        {
            CloseMenu();
        }

        private void OnDestroy()
        {
            if (_unsubscribe != null)
            {
                _unsubscribe.Invoke();
                _unsubscribe = null;
            }

            if (Current != null && Current.Pointer == Pointer)
            {
                Current = null;
            }
        }

        private void LateUpdate()
        {
            Sync();
        }

        private void Sync()
        {
            if (_dropdown == null || _tree == null || _panel == null)
            {
                return;
            }

            var rect = _dropdown.Rect();
            var parent = rect.parent != null ? rect.parent.TryCast<RectTransform>() : null;
            if (parent == null)
            {
                return;
            }

            var corners = Il2CppUi.WorldCorners(_panel.Rect());
            var panelLeft = parent.InverseTransformPoint(corners[0]).x;

            corners = Il2CppUi.WorldCorners(_tree);
            var top = parent.InverseTransformPoint(corners[1]).y;

            var bounds = parent.rect;
            var left = bounds.xMin + Margin;
            var right = panelLeft - Margin;
            if (right - left < MinWidth)
            {
                left = right - MinWidth;
            }

            var position = new Vector2(left - bounds.xMin, top - _height - bounds.yMin);
            var size = new Vector2(right - left, _height);

            if (rect.anchorMin != Vector2.zero || rect.anchorMax != Vector2.zero || rect.pivot != Vector2.zero)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = Vector2.zero;
            }

            if ((rect.anchoredPosition - position).sqrMagnitude > 0.01f)
            {
                rect.anchoredPosition = position;
            }

            if ((rect.sizeDelta - size).sqrMagnitude > 0.01f)
            {
                rect.sizeDelta = size;
            }
        }

        private static DropDownBox FindTemplate()
        {
            DropDownBox fallback = null;
            DropDownBox settings = null;

            foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<DropDownBox>()))
            {
                var box = found != null ? found.TryCast<DropDownBox>() : null;
                if (box == null || box.name == ObjectName || box.GetIl2CppType().FullName != "EFT.UI.DropDownBox")
                {
                    continue;
                }

                if (box._elementTemplate == null || box._openPanel == null || box._currentValueText == null)
                {
                    continue;
                }

                if (Il2CppUi.Path(box.transform).IndexOf("Settings", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (settings == null)
                    {
                        settings = box;
                    }

                    continue;
                }

                if (fallback == null)
                {
                    fallback = box;
                }
            }

            return fallback ?? settings;
        }

        private static HandbookNode Prune(HandbookNode node, HandbookNode parent, HashSet<string> ids)
        {
            if (node.Data.Type == ENodeType.Item)
            {
                return ids.Contains(TemplateId(node)) ? node : null;
            }

            var copy = node.Clone().Cast<HandbookNode>();
            copy.Parent = parent;
            copy.ChildrenDict = new Il2CppSystem.Collections.Generic.Dictionary<string, HandbookNode>();

            var count = 0;
            foreach (var child in Children(node))
            {
                var kept = Prune(child, copy, ids);
                if (kept == null)
                {
                    continue;
                }

                copy.ChildrenDict[kept.Id] = kept;
                count += kept.Data.Type == ENodeType.Item ? 1 : kept.Count;
            }

            if (copy.ChildrenDict.Count == 0)
            {
                return null;
            }

            copy.Count = count;
            return copy;
        }

        private static List<HandbookNode> Children(HandbookNode node)
        {
            var result = new List<HandbookNode>();
            var dict = node.ChildrenDict;
            if (dict == null)
            {
                return result;
            }

            foreach (var pair in dict)
            {
                if (pair.Value != null)
                {
                    result.Add(pair.Value);
                }
            }

            return result;
        }

        private static IEnumerable<HandbookNode> Flatten(HandbookNodes roots)
        {
            var stack = new Stack<HandbookNode>();
            foreach (var pair in roots)
            {
                var root = pair.Value;
                if (root != null && root.Id != WishlistId)
                {
                    stack.Push(root);
                }
            }

            while (stack.Count > 0)
            {
                var node = stack.Pop();
                yield return node;

                foreach (var child in Children(node))
                {
                    stack.Push(child);
                }
            }
        }

        private static string TemplateId(HandbookNode node)
        {
            var item = node.Data.Item;
            return item != null ? item.TemplateId.ToString() : node.Data.Id;
        }
    }

    internal sealed class HandbookScreenShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(HandbookScreen),
                nameof(HandbookScreen.Show),
                new[]
                {
                    typeof(EFT.InventoryLogic.InventoryController),
                    typeof(EFT.IEftSession),
                    typeof(Handbook),
                    typeof(EFT.HealthSystem.IHealthController),
                    typeof(string),
                    typeof(string),
                }
            );
        }

        [PatchPostfix]
        private static void Postfix(HandbookScreen __instance, Il2CppSystem.Threading.Tasks.Task __result)
        {
            try
            {
                AttachWhenShown(__instance, __result);
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] Handbook mod filter failed: " + ex);
            }
        }

        private static async void AttachWhenShown(HandbookScreen screen, Il2CppSystem.Threading.Tasks.Task shown)
        {
            try
            {
                if (shown != null)
                {
                    await shown.AsManaged();
                }

                if (screen != null && screen._categoriesPanel != null)
                {
                    HandbookModFilter.Attach(screen._categoriesPanel);
                }
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] Handbook mod filter failed: " + ex);
            }
        }
    }

    internal sealed class HandbookScreenClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(HandbookScreen), nameof(HandbookScreen.Close));
        }

        [PatchPrefix]
        private static void Prefix()
        {
            try
            {
                var filter = HandbookModFilter.Current;
                if (filter != null)
                {
                    filter.CloseMenu();
                }
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] Handbook mod filter failed: " + ex);
            }
        }
    }

    internal sealed class HandbookAllowedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(HandbookCategoriesPanel), nameof(HandbookCategoriesPanel.Allowed));
        }

        [PatchPostfix]
        private static void Postfix(HandbookCategoriesPanel __instance, HandbookNode node, ref bool __result)
        {
            if (!__result || !HandbookModFilter.IsActiveFor(__instance))
            {
                return;
            }

            __result = HandbookModFilter.IsModItem(node, HandbookModFilter.Current.ActiveIds);
        }
    }

    internal sealed class HandbookFilterPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BrowseCategoriesPanel), nameof(BrowseCategoriesPanel.Filter));
        }

        [PatchPostfix]
        private static void Postfix(BrowseCategoriesPanel __instance, string value, Il2CppSystem.Threading.Tasks.Task __result)
        {
            try
            {
                if (!HandbookModFilter.IsActiveFor(__instance) || (value != null && value.Length >= 3))
                {
                    return;
                }

                Watch(__instance, __result);
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] Handbook mod filter failed: " + ex);
            }
        }

        internal static async void Watch(BrowseCategoriesPanel panel, Il2CppSystem.Threading.Tasks.Task filtering)
        {
            try
            {
                if (filtering != null)
                {
                    await filtering.AsManaged();
                }

                var filter = HandbookModFilter.Current;
                if (filter != null && HandbookModFilter.IsActiveFor(panel) && filter.WasReset())
                {
                    filter.Apply();
                }
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] Handbook search failed: " + ex);
            }
        }
    }
}
