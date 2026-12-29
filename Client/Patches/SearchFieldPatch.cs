using System;
using System.Reflection;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using StashSort.Core;
using StashSort.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace StashSort.Patches
{
    /// <summary>
    /// Adds the grid filter field next to the stash Sort button (out of raid only). The field is
    /// created once per <see cref="SimpleStashPanel"/> and shown/hidden on every Show.
    /// </summary>
    internal class SearchFieldPatch : ModulePatch
    {
        private const string Placeholder = "Filter stash…";
        private const float FieldWidth = 180f;
        internal const float MinFieldWidth = 90f;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SimpleStashPanel), nameof(SimpleStashPanel.Show));
        }

        [PatchPostfix]
        public static void Postfix(SimpleStashPanel __instance, CompoundItem item, InventoryController inventoryController,
            ItemsPanel.EItemsTab tab)
        {
            try
            {
                var host = __instance.GetComponent<FilterFieldHost>();
                var sortPanel = __instance._gridSortPanel;
                // Show no longer takes inRaid on 5.0; ItemsPanelRaidPatch records it.
                bool wanted = !ItemsPanelRaidPatch.InRaid && Settings.SearchEnabled.Value && sortPanel != null
                    && tab == ItemsPanel.EItemsTab.Gear && item != null && inventoryController != null
                    && inventoryController.IsAllowedToSort(item);

                if (!wanted)
                {
                    if (host != null && host.Field != null)
                        host.Field.gameObject.SetActive(false); // OnDisable clears the filter
                    return;
                }

                if (host == null || host.Field == null)
                {
                    var input = CreateField(__instance, sortPanel);
                    if (input == null)
                        return;
                    if (host == null)
                        host = __instance.gameObject.AddComponent<FilterFieldHost>();
                    host.Field = input.gameObject.AddComponent<FilterField>();
                    host.Field.Init(input, __instance.transform);
                    host.Field.SetAnchors(__instance._sortingTableTab, __instance._searchTab, __instance._moneyCountPanel);
                }
                host.Field.gameObject.SetActive(true);
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Could not add the stash filter field: {e}");
            }
        }

        // The field lives in the stash header row (next to the Search / Sort table tabs) and is
        // excluded from that row's layout group, so no vanilla control moves. FilterField
        // positions it right of the Sort table tab every frame.
        private static TMP_InputField CreateField(SimpleStashPanel panel, GridSortPanel sortPanel)
        {
            Transform anchor = panel._sortingTableTab != null ? panel._sortingTableTab.transform
                : panel._searchTab != null ? panel._searchTab.transform : null;
            var parent = anchor != null ? anchor.parent : null;
            if (parent == null)
            {
                Plugin.LogSource.LogWarning("Stash header not found; the stash filter field is not shown.");
                return null;
            }

            TMP_InputField field = null;
            var template = FindTemplate();
            if (template != null)
            {
                try
                {
                    field = CloneTemplate(template, parent);
                }
                catch (Exception e)
                {
                    Plugin.LogSource.LogWarning($"Could not clone the stash search field, using a plain one: {e.Message}");
                    field = null;
                }
            }
            if (field == null)
                field = BuildMinimal(panel, parent);

            field.gameObject.name = "StashSortFilter";
            field.transform.SetAsLastSibling();
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = 64;
            field.text = string.Empty;
            var placeholder = field.placeholder as TMP_Text;
            if (placeholder != null)
                placeholder.text = Placeholder;

            var element = field.GetComponent<LayoutElement>();
            if (element == null)
                element = field.gameObject.AddComponent<LayoutElement>();
            element.ignoreLayout = true;

            var rect = (RectTransform)field.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(FieldWidth, 24f);
            return field;
        }

        private static TMP_InputField FindTemplate()
        {
            var context = ItemUiContext.Instance;
            if (context == null)
                return null;
            var window = context._stashSearchWindow;
            if (window == null)
                return null;
            var template = window._searchField;
            return template != null ? template : null;
        }

        private static TMP_InputField CloneTemplate(TMP_InputField template, Transform parent)
        {
            // Instantiate under an inactive holder so no copied behaviour gets Awake/OnEnable before
            // it is stripped.
            var holder = new GameObject("StashSortFilterHolder");
            holder.SetActive(false);
            GameObject go = null;
            try
            {
                go = UnityEngine.Object.Instantiate(template.gameObject, holder.transform, false);
                // Drop game/mod behaviours (localizers, UI Fixes' key listener, ...); keep anything that
                // is part of the field's UI, including EFT subclasses such as CustomTextMeshProUGUI.
                foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour != null && !IsFieldUiComponent(behaviour))
                        UnityEngine.Object.DestroyImmediate(behaviour);
                }
                var field = go.GetComponent<TMP_InputField>();
                if (field == null || field.textComponent == null || field.textViewport == null || field.placeholder == null)
                {
                    Plugin.LogSource.LogWarning("Cloned stash search field is incomplete, using a plain one.");
                    UnityEngine.Object.Destroy(go);
                    return null;
                }
                // Fresh events: never inherit persistent listeners pointing at the search window.
                field.onValueChanged = new TMP_InputField.OnChangeEvent();
                field.onEndEdit = new TMP_InputField.SubmitEvent();
                field.onSubmit = new TMP_InputField.SubmitEvent();
                field.onSelect = new TMP_InputField.SelectionEvent();
                field.onDeselect = new TMP_InputField.SelectionEvent();

                go.SetActive(false);
                go.transform.SetParent(parent, false);
                go.SetActive(true);
                return field;
            }
            catch
            {
                if (go != null)
                    UnityEngine.Object.Destroy(go);
                throw;
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
            }
        }

        private static bool IsFieldUiComponent(MonoBehaviour behaviour)
        {
            if (behaviour is Graphic || behaviour is Selectable || behaviour is TMP_Text || behaviour is TMP_InputField
                || behaviour is ILayoutElement || behaviour is ILayoutController)
                return true;
            var ns = behaviour.GetType().Namespace ?? string.Empty;
            return ns.StartsWith("UnityEngine", StringComparison.Ordinal) || ns.StartsWith("TMPro", StringComparison.Ordinal);
        }

        private static TMP_InputField BuildMinimal(SimpleStashPanel panel, Transform parent)
        {
            var go = new GameObject("StashSortFilter");
            go.AddComponent<RectTransform>();
            go.SetActive(false);
            go.transform.SetParent(parent, false);

            var background = go.AddComponent<Image>();
            background.color = new Color(0f, 0f, 0f, 0.6f);

            var area = new GameObject("Text Area");
            area.AddComponent<RectTransform>();
            area.transform.SetParent(go.transform, false);
            area.AddComponent<RectMask2D>();
            var areaRect = (RectTransform)area.transform;
            Stretch(areaRect, 6f, 2f);

            var font = FindFont(panel);
            var text = MakeText(area.transform, "Text", font, new Color(0.9f, 0.9f, 0.9f, 1f), FontStyles.Normal);
            var placeholder = MakeText(area.transform, "Placeholder", font, new Color(0.6f, 0.6f, 0.6f, 0.8f), FontStyles.Italic);

            var field = go.AddComponent<TMP_InputField>();
            field.targetGraphic = background;
            field.textViewport = areaRect;
            field.textComponent = text;
            field.placeholder = placeholder;
            if (font != null)
                field.fontAsset = font;
            field.pointSize = 14f;
            go.SetActive(true);
            return field;
        }

        private static TextMeshProUGUI MakeText(Transform parent, string name, TMP_FontAsset font, Color color, FontStyles style)
        {
            var go = new GameObject(name);
            go.AddComponent<RectTransform>();
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.fontSize = 14f;
            text.color = color;
            text.fontStyle = style;
            text.enableWordWrapping = false;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch((RectTransform)go.transform, 0f, 0f);
            return text;
        }

        private static TMP_FontAsset FindFont(SimpleStashPanel panel)
        {
            var existing = panel.GetComponentInChildren<TMP_Text>(true);
            return existing != null ? existing.font : null;
        }

        private static void Stretch(RectTransform rect, float padX, float padY)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padX, padY);
            rect.offsetMax = new Vector2(-padX, -padY);
        }
    }

    /// <summary>
    /// Records whether the inventory screen was opened in raid. On 5.0 <see cref="SimpleStashPanel.Show"/>
    /// no longer receives that flag, but <see cref="ItemsPanel.Show"/> still does and runs first.
    /// </summary>
    internal class ItemsPanelRaidPatch : ModulePatch
    {
        internal static bool InRaid;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemsPanel), nameof(ItemsPanel.Show));
        }

        [PatchPrefix]
        public static void Prefix(bool inRaid)
        {
            InRaid = inRaid;
        }
    }

    /// <summary>Clears the filter when the stash panel closes so other screens aren't left dimmed.</summary>
    internal class SearchFieldClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SimpleStashPanel), nameof(SimpleStashPanel.Close));
        }

        [PatchPrefix]
        public static void Prefix(SimpleStashPanel __instance)
        {
            try
            {
                var host = __instance.GetComponent<FilterFieldHost>();
                if (host != null && host.Field != null)
                    host.Field.ClearText();
                else
                    GridFilter.Clear();
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Could not clear the stash filter on close: {e}");
            }
        }
    }

    /// <summary>
    /// While the filter field has focus, swallow game commands (the vanilla stash search window does the
    /// same in its TranslateCommand) and let Esc clear the field instead of closing the screen.
    /// </summary>
    internal class SearchFieldInputPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SimpleStashPanel), nameof(SimpleStashPanel.TranslateCommand));
        }

        // Prefix, so vanilla's pin/lock hotkey handling never runs while typing.
        [PatchPrefix]
        public static bool Prefix(SimpleStashPanel __instance, ECommand command, ref InputNode.ETranslateResult __result)
        {
            try
            {
                var host = __instance.GetComponent<FilterFieldHost>();
                if (host == null || host.Field == null || !host.Field.IsTyping)
                    return true;
                if (command.IsCommand(ECommand.Escape))
                {
                    host.Field.ClearText();
                    __result = InputNode.ETranslateResult.Block;
                    return false;
                }
                __result = InputNode.ETranslateResult.BlockAll;
                return false;
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Stash filter input handling failed: {e}");
                return true;
            }
        }
    }

    /// <summary>Marker on the stash panel pointing at its filter field.</summary>
    internal class FilterFieldHost : MonoBehaviour
    {
        public FilterFieldHost(IntPtr pointer) : base(pointer)
        {
        }

        public FilterField Field;
    }

    /// <summary>Drives the filter from the input field; re-applies periodically while a query is active.</summary>
    internal class FilterField : MonoBehaviour
    {
        private const float ReapplyInterval = 0.5f;

        public FilterField(IntPtr pointer) : base(pointer)
        {
        }

        private TMP_InputField _input;
        private Transform _root;
        private Core.SearchQuery _query;
        private float _nextApply;
        private bool _focusedLastFrame;
        private RectTransform _tableTab;
        private RectTransform _searchTab;
        private RectTransform _money;
        private readonly Il2CppStructArray<Vector3> _corners = new Il2CppStructArray<Vector3>(4);
        // Kept so RemoveListener gets the same game delegate AddListener did.
        private UnityEngine.Events.UnityAction<string> _onTextChanged;

        public bool IsTyping
        {
            get { return _input != null && (_input.isFocused || _focusedLastFrame); }
        }

        public void Init(TMP_InputField input, Transform root)
        {
            _input = input;
            _root = root;
            _onTextChanged = new Action<string>(OnTextChanged);
            _input.onValueChanged.AddListener(_onTextChanged);
        }

        public void SetAnchors(Component tableTab, Component searchTab, Component money)
        {
            _tableTab = tableTab != null ? tableTab.transform as RectTransform : null;
            _searchTab = searchTab != null ? searchTab.transform as RectTransform : null;
            _money = money != null ? money.transform as RectTransform : null;
            Reposition();
        }

        // Right of the Sort table tab (or the Search tab when the table tab is hidden), same
        // height, stretching up to the money panel. Header layout can change, so this runs
        // every frame; it is a handful of vector maths.
        private void Reposition()
        {
            var rect = transform as RectTransform;
            var parent = rect != null ? rect.parent as RectTransform : null;
            if (parent == null)
                return;
            var anchor = _tableTab != null && _tableTab.gameObject.activeInHierarchy ? _tableTab
                : _searchTab != null && _searchTab.gameObject.activeInHierarchy ? _searchTab : null;
            if (anchor == null)
                return;

            anchor.GetWorldCorners(_corners); // 0 bottom-left, 1 top-left, 2 top-right, 3 bottom-right
            var bottomRight = parent.InverseTransformPoint(_corners[3]);
            var topRight = parent.InverseTransformPoint(_corners[2]);
            float left = bottomRight.x + 6f;
            float height = Mathf.Max(16f, topRight.y - bottomRight.y);
            float width = 180f;

            if (_money != null && _money.gameObject.activeInHierarchy)
            {
                _money.GetWorldCorners(_corners);
                float limit = parent.InverseTransformPoint(_corners[0]).x - 6f;
                if (limit > left)
                    width = Mathf.Clamp(limit - left, SearchFieldPatch.MinFieldWidth, 180f);
            }

            rect.sizeDelta = new Vector2(width, height);
            rect.localPosition = new Vector3(left, (topRight.y + bottomRight.y) * 0.5f, 0f);
        }

        public void ClearText()
        {
            if (_input != null && !string.IsNullOrEmpty(_input.text))
                _input.text = string.Empty; // fires OnTextChanged -> Clear
            _query = null;
            GridFilter.Clear();
        }

        private void OnTextChanged(string text)
        {
            try
            {
                var q = Core.SearchQuery.Parse(text);
                if (q.IsEmpty)
                {
                    _query = null;
                    GridFilter.Clear();
                    return;
                }
                _query = q;
                GridFilter.SetRoot(_root);
                GridFilter.Apply(q);
                _nextApply = Time.unscaledTime + ReapplyInterval;
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Stash filter failed: {e}");
            }
        }

        // Interval re-apply picks up items added/moved/re-rendered (pooled views, Transparency
        // binding resets) without hooking every grid event.
        private void Update()
        {
            if (_query == null || Time.unscaledTime < _nextApply)
                return;
            _nextApply = Time.unscaledTime + ReapplyInterval;
            if (_root == null)
                return;
            GridFilter.SetRoot(_root);
            GridFilter.Apply(_query);
        }

        // LateUpdate runs after the EventSystem, so TMP's own Esc handling (which may restore the
        // pre-edit text) has already happened.
        private void LateUpdate()
        {
            try
            {
                if (_input == null)
                    return;
                Reposition();
                if (Input.GetKeyDown(KeyCode.Escape) && IsTyping)
                    ClearText();
                _focusedLastFrame = _input.isFocused;
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Stash filter Esc handling failed: {e}");
            }
        }

        private void OnDisable()
        {
            try
            {
                _focusedLastFrame = false;
                ClearText();
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Could not clear the stash filter: {e}");
            }
        }

        private void OnDestroy()
        {
            if (_input != null && _onTextChanged != null)
                _input.onValueChanged.RemoveListener(_onTextChanged);
        }
    }
}
