using System.Linq;
using SRDebugger.UI.Tabs;

namespace SRDebugger.OptionsExtend
{
    using System;
    using System.Collections.Generic;
    using Internal;
    using Services;
    using SRF;
    using SRF.UI.Layout;
    using UI.Controls;
    using UI.Controls.Data;
    using UI.Other;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// Drop-in replacement for the vendor Options tab controller.
    /// Fields are copied from the original component before <see cref="Awake"/>.
    /// </summary>
    public class ExtendedOptionsTabController : SRMonoBehaviourEx
    {
        internal static OptionsTabController PendingCopy;

        private class CategoryInstance
        {
            public CategoryGroup CategoryGroup { get; private set; }
            public readonly List<OptionsControlBase> Options = new List<OptionsControlBase>();

            public CategoryInstance(CategoryGroup group)
            {
                CategoryGroup = group;
            }
        }

        private readonly List<OptionsControlBase> _controls = new List<OptionsControlBase>();
        private readonly List<CategoryInstance> _categories = new List<CategoryInstance>();

        private readonly Dictionary<OptionDefinition, OptionsControlBase> _options =
            new Dictionary<OptionDefinition, OptionsControlBase>();

        private const string RootCategoryTitle = "功能列表";
        private const string BackButtonName = "返回";
        private const string SearchPlaceholder = "搜索...";
        private const float SearchBarHeight = 36f;
        private const float SearchBarTopMargin = 6f;

        private bool _queueRefresh;
        private bool _selectionModeEnabled;
        private Canvas _optionCanvas;
        private float _lastLiveBindRefreshTime;
        private string _selectedCategory;
        private InputField _searchInputField;
        private string _searchText = "";
        private GameObject _topOptionsContainer;

        [RequiredField] public ActionControl ActionControlPrefab;

        [RequiredField] public CategoryGroup CategoryGroupPrefab;

        [RequiredField] public RectTransform ContentContainer;

        [RequiredField] public GameObject NoOptionsNotice;

        [RequiredField] public Toggle PinButton;

        [RequiredField] public GameObject PinPromptSpacer;

        [RequiredField] public GameObject PinPromptText;

        protected override void Awake()
        {
            if (PendingCopy != null)
            {
                CopyFieldsFrom(PendingCopy);
                PendingCopy = null;
            }

            base.Awake();
        }

        private void CopyFieldsFrom(OptionsTabController source)
        {
            ActionControlPrefab = source.ActionControlPrefab;
            CategoryGroupPrefab = source.CategoryGroupPrefab;
            ContentContainer = source.ContentContainer;
            NoOptionsNotice = source.NoOptionsNotice;
            PinButton = source.PinButton;
            PinPromptSpacer = source.PinPromptSpacer;
            PinPromptText = source.PinPromptText;
        }

        protected override void Start()
        {
            base.Start();

            PinButton.onValueChanged.AddListener(SetSelectionModeEnabled);

            PinPromptText.SetActive(false);

            CreateSearchField();
            Populate();

            _optionCanvas = GetComponent<Canvas>();

            Service.Options.OptionsUpdated += OnOptionsUpdated;
            Service.PinnedUI.OptionPinStateChanged += OnOptionPinnedStateChanged;
        }

        protected override void OnDestroy()
        {
            if (Service.Options != null)
            {
                Service.Options.OptionsUpdated -= OnOptionsUpdated;
            }

            if (Service.PinnedUI != null)
            {
                Service.PinnedUI.OptionPinStateChanged -= OnOptionPinnedStateChanged;
            }

            base.OnDestroy();
        }

        private void OnOptionPinnedStateChanged(OptionDefinition optionDefinition, bool isPinned)
        {
            if (_options.ContainsKey(optionDefinition))
            {
                _options[optionDefinition].IsSelected = isPinned;
            }
        }

        private void OnOptionsUpdated(object sender, EventArgs eventArgs)
        {
            Clear();
            Populate();
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            Service.Panel.VisibilityChanged += PanelOnVisibilityChanged;
        }

        protected override void OnDisable()
        {
            SetSelectionModeEnabled(false);

            if (Service.Panel != null)
            {
                Service.Panel.VisibilityChanged -= PanelOnVisibilityChanged;
            }

            base.OnDisable();
        }

        protected override void Update()
        {
            base.Update();

            if (_queueRefresh)
            {
                _queueRefresh = false;
                Refresh();
            }

            if (_optionCanvas != null && _optionCanvas.enabled && SRDebug.Instance != null &&
                SRDebug.Instance.IsDebugPanelVisible)
            {
                var t = Time.unscaledTime;
                if (t - _lastLiveBindRefreshTime >= 1f)
                {
                    _lastLiveBindRefreshTime = t;
                    Refresh();
                }
            }
        }

        private void PanelOnVisibilityChanged(IDebugPanelService debugPanelService, bool b)
        {
            if (!b)
            {
                SetSelectionModeEnabled(false);
                ClearSearchText();
                _selectedCategory = null;
                Clear();
                Populate();

                Refresh();
            }
            else if (b && CachedGameObject.activeInHierarchy)
            {
                Refresh();
            }

            if (_optionCanvas != null)
            {
                _optionCanvas.enabled = b;
            }
        }

        public void SetSelectionModeEnabled(bool isEnabled)
        {
            if (_selectionModeEnabled == isEnabled)
            {
                return;
            }

            _selectionModeEnabled = isEnabled;

            PinButton.isOn = isEnabled;
            PinPromptText.SetActive(isEnabled);

            foreach (var kv in _options)
            {
                kv.Value.SelectionModeEnabled = isEnabled;

                if (isEnabled)
                {
                    kv.Value.IsSelected = Service.PinnedUI.HasPinned(kv.Key);
                }
            }

            foreach (var cat in _categories)
            {
                cat.CategoryGroup.SelectionModeEnabled = isEnabled && cat.Options.Count > 0;
            }

            RefreshCategorySelection();

            if (isEnabled)
            {
                return;
            }
        }

        private void Refresh()
        {
            for (var i = 0; i < _options.Count; i++)
            {
                _controls[i].Refresh();
                _controls[i].SelectionModeEnabled = _selectionModeEnabled;
                _controls[i].IsSelected = Service.PinnedUI.HasPinned(_controls[i].Option);
            }
        }

        private void CommitPinnedOptions()
        {
            foreach (var kv in _options)
            {
                var control = kv.Value;

                if (control.IsSelected && !Service.PinnedUI.HasPinned(kv.Key))
                {
                    Service.PinnedUI.Pin(kv.Key);
                }
                else if (!control.IsSelected && Service.PinnedUI.HasPinned(kv.Key))
                {
                    Service.PinnedUI.Unpin(kv.Key);
                }
            }
        }

        private bool _isTogglingCategory;

        private void RefreshCategorySelection()
        {
            _isTogglingCategory = true;

            foreach (var cat in _categories)
            {
                var allSelected = true;

                for (var i = 0; i < cat.Options.Count; i++)
                {
                    if (!cat.Options[i].IsSelected)
                    {
                        allSelected = false;
                        break;
                    }
                }

                cat.CategoryGroup.IsSelected = allSelected;
            }

            _isTogglingCategory = false;
        }

        private void OnOptionSelectionToggle(bool selected)
        {
            if (!_isTogglingCategory)
            {
                RefreshCategorySelection();
                CommitPinnedOptions();
            }
        }

        private void OnCategorySelectionToggle(CategoryInstance category, bool selected)
        {
            if (_isTogglingCategory)
            {
                return;
            }

            _isTogglingCategory = true;

            for (var i = 0; i < category.Options.Count; i++)
            {
                category.Options[i].IsSelected = selected;
            }

            _isTogglingCategory = false;

            CommitPinnedOptions();
        }

        #region Initialisation

        protected void Populate()
        {
            var sortedOptions = BuildSortedOptions();

            SetPinUiVisible(true);

            if (IsSearchActive)
            {
                var hasSearchResults = CreateSearchResults(sortedOptions);
                NoOptionsNotice.SetActive(!hasSearchResults);
                RefreshCategorySelection();
                return;
            }

            while (!IsRootMenu && !HasPath(sortedOptions, _selectedCategory))
            {
                _selectedCategory = CategoryPath.GetParent(_selectedCategory);
            }
            var hasCreated = IsRootMenu
                ? CreateRootMenu(sortedOptions)
                : CreateCategoryDetail(sortedOptions);

            NoOptionsNotice.SetActive(!hasCreated);

            RefreshCategorySelection();
        }

        private Dictionary<string, List<OptionDefinition>> BuildSortedOptions()
        {
            var sortedOptions = new Dictionary<string, List<OptionDefinition>>();

            foreach (var option in Service.Options.Options)
            {
                if (!OptionControlFactory.CanCreateControl(option))
                {
                    if (option.IsProperty)
                    {
                        Debug.LogError("[SRDebugger.OptionsExtend] Unsupported property type: {0} (on property {1})".Fmt(option.Property.PropertyType, option.Property));
                    }
                    else
                    {
                        Debug.LogError("[SRDebugger.OptionsExtend] Unsupported method signature: {0}".Fmt(option.Name));
                    }
                    continue;
                }

                List<OptionDefinition> memberList;

                if (!sortedOptions.TryGetValue(option.Category, out memberList))
                {
                    memberList = new List<OptionDefinition>();
                    sortedOptions.Add(option.Category, memberList);
                }

                memberList.Add(option);
            }

            return sortedOptions;
        }

        private bool CreateRootMenu(Dictionary<string, List<OptionDefinition>> sortedOptions)
        {
            SetSelectionModeEnabled(false);

            var hasCreated = false;

            var topOptions = sortedOptions.Values
                .SelectMany(list => list)
                .Where(o => o.SortPriority < 0)
                .OrderBy(o => o.SortPriority)
                .ToList();

            if (topOptions.Count > 0)
            {
                var topContainer = CreateTopOptionsContainer();

                foreach (var option in topOptions)
                {
                    var control = OptionControlFactory.CreateControl(option, option.Category);
                    if (control == null)
                    {
                        Debug.LogError("[SRDebugger.OptionsExtend] Failed to create option control for {0}".Fmt(option.Name));
                        continue;
                    }

                    control.CachedTransform.SetParent(topContainer, false);
                    control.IsSelected = Service.PinnedUI.HasPinned(option);
                    control.SelectionModeEnabled = _selectionModeEnabled;
                    control.SelectionModeToggle.onValueChanged.AddListener(OnOptionSelectionToggle);
                    _options.Add(option, control);
                    _controls.Add(control);
                    hasCreated = true;
                }
            }

            var categoryInstance = CreateEmptyCategory(RootCategoryTitle, false);
            var rootSegments = CategoryPath.CollectChildSegments(
                sortedOptions.Where(kv => kv.Value.Count > 0).Select(kv => kv.Key),
                null);

            foreach (var root in rootSegments)
            {
                var control = CreateNavigationButton(root, () => EnterCategory(root));
                if (control == null)
                {
                    continue;
                }

                control.CachedTransform.SetParent(categoryInstance.CategoryGroup.Container, false);
                hasCreated = true;
            }

            return hasCreated;
        }

        private RectTransform CreateTopOptionsContainer()
        {
            var go = new GameObject("SR_TopOptions", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(ContentContainer, false);
            rt.localScale = Vector3.one;

            var flow = go.AddComponent<FlowLayoutGroup>();
            flow.ChildForceExpandWidth = false;
            flow.ChildForceExpandHeight = false;
            flow.Spacing = 4f;
            flow.padding = new RectOffset(0, 0, 0, 4);
            flow.childAlignment = TextAnchor.UpperLeft;

            _topOptionsContainer = go;
            return rt;
        }

        private bool CreateSearchResults(Dictionary<string, List<OptionDefinition>> sortedOptions)
        {
            SetSelectionModeEnabled(false);

            var hasCreated = false;
            var filter = _searchText.Trim();

            foreach (var kv in sortedOptions.OrderBy(p => p.Key))
            {
                var matched = kv.Value
                    .Where(o => o.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();

                if (matched.Count == 0)
                {
                    continue;
                }

                CreateCategory(kv.Key, matched, true);
                hasCreated = true;
            }

            return hasCreated;
        }

        private bool CreateCategoryDetail(Dictionary<string, List<OptionDefinition>> sortedOptions)
        {
            var childSegments = CategoryPath.CollectChildSegments(
                sortedOptions.Where(kv => kv.Value.Count > 0).Select(kv => kv.Key),
                _selectedCategory);

            List<OptionDefinition> options;
            if (!sortedOptions.TryGetValue(_selectedCategory, out options))
            {
                options = new List<OptionDefinition>();
            }

            if (childSegments.Count == 0 && options.Count == 0)
            {
                return false;
            }

            var title = CategoryPath.GetDisplayName(_selectedCategory);
            var categoryInstance = options.Count > 0
                ? CreateCategory(title, options)
                : CreateEmptyCategory(title, false);

            AddBackButton(categoryInstance);
            InsertChildNavigationButtons(categoryInstance, childSegments);
            return childSegments.Count > 0 || categoryInstance.Options.Count > 0;
        }

        private static bool HasPath(Dictionary<string, List<OptionDefinition>> sortedOptions, string path)
        {
            foreach (var kv in sortedOptions)
            {
                if (kv.Value.Count == 0)
                {
                    continue;
                }

                if (CategoryPath.IsUnder(kv.Key, path))
                {
                    return true;
                }
            }

            return false;
        }

        private void InsertChildNavigationButtons(CategoryInstance categoryInstance, List<string> childSegments)
        {
            var insertIndex = 1;
            foreach (var child in childSegments)
            {
                var childPath = CategoryPath.Combine(_selectedCategory, child);
                var control = CreateNavigationButton(child, () => EnterCategory(childPath));
                if (control == null)
                {
                    continue;
                }

                control.CachedTransform.SetParent(categoryInstance.CategoryGroup.Container, false);
                control.CachedTransform.SetSiblingIndex(insertIndex);
                insertIndex++;
            }
        }

        private CategoryInstance CreateCategory(string title, List<OptionDefinition> options, bool allowPinSelection = true)
        {
            options.Sort((d1, d2) => d1.SortPriority.CompareTo(d2.SortPriority));

            var categoryInstance = CreateEmptyCategory(title, allowPinSelection);

            foreach (var option in options)
            {
                var control = OptionControlFactory.CreateControl(option, title);

                if (control == null)
                {
                    Debug.LogError("[SRDebugger.OptionsExtend] Failed to create option control for {0}".Fmt(option.Name));
                    continue;
                }

                categoryInstance.Options.Add(control);
                control.CachedTransform.SetParent(categoryInstance.CategoryGroup.Container, false);
                control.IsSelected = Service.PinnedUI.HasPinned(option);
                control.SelectionModeEnabled = _selectionModeEnabled;
                control.SelectionModeToggle.onValueChanged.AddListener(OnOptionSelectionToggle);

                _options.Add(option, control);
                _controls.Add(control);
            }

            return categoryInstance;
        }

        private CategoryInstance CreateEmptyCategory(string title, bool allowPinSelection)
        {
            var groupInstance = SRInstantiate.Instantiate(CategoryGroupPrefab);
            var categoryInstance = new CategoryInstance(groupInstance);

            _categories.Add(categoryInstance);

            groupInstance.CachedTransform.SetParent(ContentContainer, false);
            groupInstance.Header.text = title;
            groupInstance.SelectionModeEnabled = allowPinSelection && _selectionModeEnabled;

            if (allowPinSelection)
            {
                categoryInstance.CategoryGroup.SelectionToggle.onValueChanged.AddListener(
                    b => OnCategorySelectionToggle(categoryInstance, b));
            }

            return categoryInstance;
        }

        private OptionsControlBase CreateNavigationButton(string title, Action onClick)
        {
            var option = OptionDefinition.FromMethod(title, onClick, RootCategoryTitle);
            var control = OptionControlFactory.CreateControl(option, RootCategoryTitle);

            if (control == null)
            {
                Debug.LogError("[SRDebugger.OptionsExtend] Failed to create navigation control for {0}".Fmt(title));
                return null;
            }

            control.SelectionModeEnabled = false;
            return control;
        }

        private void AddBackButton(CategoryInstance categoryInstance)
        {
            var control = CreateNavigationButton(BackButtonName, BackToParent);
            if (control == null)
            {
                return;
            }

            control.CachedTransform.SetParent(categoryInstance.CategoryGroup.Container, false);
            control.CachedTransform.SetAsFirstSibling();
        }

        private void EnterCategory(string category)
        {
            SetSelectionModeEnabled(false);
            _selectedCategory = category;
            Clear();
            Populate();
        }

        private void BackToParent()
        {
            SetSelectionModeEnabled(false);
            _selectedCategory = CategoryPath.GetParent(_selectedCategory);
            Clear();
            Populate();
        }

        private bool IsRootMenu
        {
            get { return string.IsNullOrEmpty(_selectedCategory); }
        }

        private bool IsSearchActive
        {
            get { return !string.IsNullOrWhiteSpace(_searchText); }
        }

        private void CreateSearchField()
        {
            if (_searchInputField != null)
            {
                return;
            }

            var scrollRect = ContentContainer.GetComponentInParent<ScrollRect>();
            if (scrollRect == null)
            {
                return;
            }

            var parent = scrollRect.transform as RectTransform;
            var inputGo = DefaultControls.CreateInputField(new DefaultControls.Resources());
            inputGo.name = "SR_SearchField";
            inputGo.transform.SetParent(parent, false);
            inputGo.transform.SetAsLastSibling();

            var rect = inputGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -SearchBarTopMargin);
            rect.sizeDelta = new Vector2(0f, SearchBarHeight);

            _searchInputField = inputGo.GetComponent<InputField>();
            ApplySearchFieldStyle(_searchInputField);

            AdjustViewportForSearchBar(scrollRect);

#if UNITY_5_3_OR_NEWER
            _searchInputField.onValueChanged.AddListener(OnSearchTextChanged);
#else
            _searchInputField.onValueChange.AddListener(OnSearchTextChanged);
#endif
        }

        private void ApplySearchFieldStyle(InputField inputField)
        {
            var font = GetSearchFieldFont();

            var text = inputField.textComponent;
            if (text != null)
            {
                text.font = font;
                text.fontSize = 14;
                text.color = Color.white;
                text.supportRichText = false;
                text.raycastTarget = false;
            }

            var placeholder = inputField.placeholder as Text;
            if (placeholder != null)
            {
                placeholder.font = font;
                placeholder.text = SearchPlaceholder;
                placeholder.fontStyle = FontStyle.Italic;
                placeholder.fontSize = 14;
                placeholder.color = new Color(0.74f, 0.74f, 0.74f, 1f);
                placeholder.raycastTarget = false;
            }

            var background = inputField.GetComponent<Image>();
            if (background != null)
            {
                background.color = new Color(0.26f, 0.26f, 0.26f, 1f);
                background.raycastTarget = true;
            }

            inputField.lineType = InputField.LineType.SingleLine;
            inputField.readOnly = false;
            inputField.customCaretColor = true;
            inputField.caretColor = Color.white;
        }

        private Font GetSearchFieldFont()
        {
            if (PinPromptText != null)
            {
                var referenceText = PinPromptText.GetComponent<Text>();
                if (referenceText != null && referenceText.font != null)
                {
                    return referenceText.font;
                }
            }

            var legacyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (legacyFont != null)
            {
                return legacyFont;
            }

            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private static void AdjustViewportForSearchBar(ScrollRect scrollRect)
        {
            var viewport = scrollRect.viewport;
            if (viewport == null)
            {
                return;
            }

            var topInset = SearchBarTopMargin + SearchBarHeight + 6f;
            viewport.offsetMax = new Vector2(viewport.offsetMax.x, -topInset);
        }

        private void OnSearchTextChanged(string text)
        {
            _searchText = text ?? "";
            _selectedCategory = null;
            SetSelectionModeEnabled(false);
            Clear();
            Populate();
        }

        private void ClearSearchText()
        {
            _searchText = "";

            if (_searchInputField == null)
            {
                return;
            }

#if UNITY_5_3_OR_NEWER
            _searchInputField.SetTextWithoutNotify("");
#else
            _searchInputField.text = "";
#endif
        }

        private void SetPinUiVisible(bool visible)
        {
            if (!visible)
            {
                SetSelectionModeEnabled(false);
            }

            PinButton.gameObject.SetActive(visible);
            PinPromptText.SetActive(visible && _selectionModeEnabled);

            if (PinPromptSpacer != null)
            {
                PinPromptSpacer.SetActive(false);
            }
        }

        void Clear()
        {
            if (_topOptionsContainer != null)
            {
                Destroy(_topOptionsContainer);
                _topOptionsContainer = null;
            }

            foreach (var categoryInstance in _categories)
            {
                Destroy(categoryInstance.CategoryGroup.gameObject);
            }

            _categories.Clear();
            _controls.Clear();
            _options.Clear();
        }

        #endregion
    }
}
