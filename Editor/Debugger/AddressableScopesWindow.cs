using System;
using System.Collections.Generic;
using System.Linq;
using Commons.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Commons.Addressables.Editor
{
    /// <summary>
    /// Live view of every <see cref="AssetScope"/> and the handles it holds — who loaded what, for how long — to pinpoint
    /// leaks. Flags scopes whose owner was destroyed without disposing them. Complements Unity's Addressables Profiler
    /// module, which shows bundles and reference counts but not which code holds them.
    /// </summary>
    internal sealed class AddressableScopesWindow : EditorWindow
    {
        private const string MENU_PATH = "Tools/Commons/Addressable Scopes";
        private const string TITLE = "Addressable Scopes";
        private const string PROFILER_MENU_PATH = "Window/Analysis/Profiler";
        private const string CAPTURE_STACKS_PREF = "Commons.Addressables.CaptureStackTraces";

        private const string CAPTURE_STACKS_LABEL = "Capture Load Stacks";
        private const string SUSPECTS_ONLY_LABEL = "Suspected Leaks Only";
        private const string BY_KEY_LABEL = "By Key";
        private const string PROFILER_LABEL = "Unity Profiler";
        private const string SUMMARY_FORMAT = "{0} scope(s) · {1} handle(s) · {2} suspected leak(s)";
        private const string SCOPE_HEADER_FORMAT = "{0}  —  {1} handle(s), {2:0.0}s";
        private const string ENTRY_FORMAT = "{0}   [{1}]   {2} {3:P0}{4}   {5:0.0}s";
        private const string KEY_COUNT_FORMAT = "{0}   ×{1}";
        private const string INSTANCE_SUFFIX = "   (instance)";
        private const string OWNER_DESTROYED_LABEL = "Owner destroyed — scope never disposed (leak)";
        private const string NO_OWNER_LABEL = "No owner";
        private const string RELEASED_STATUS = "Released";
        private const string LOAD_STACK_LABEL = "Load stack";
        private const string EMPTY_PLAYING_HELP = "No live AssetScopes.";
        private const string EMPTY_EDIT_HELP = "Enter Play mode to inspect AssetScopes. Turn on 'Capture Load Stacks' first to record where each handle was loaded.";
        private const string EDIT_MODE_HELP = "Scopes still listed outside Play mode were never disposed (or belong to editor tooling).";

        private const long REPAINT_INTERVAL_MILLISECONDS = 500;
        private const int GUID_LENGTH = 32;
        private const float STACK_HEIGHT = 120f;

        private readonly HashSet<AssetScope> _expandedScopes = new();
        private readonly HashSet<AssetScopeEntry> _expandedStacks = new();

        private string _search = string.Empty;
        private bool _suspectsOnly;
        private bool _showByKey;

        [MenuItem(MENU_PATH)]
        private static void Open()
            => GetWindow<AddressableScopesWindow>(TITLE);

        [InitializeOnLoadMethod]
        private static void RestoreCaptureSetting()
            => AssetScopeRegistry.CaptureStackTraces = EditorPrefs.GetBool(CAPTURE_STACKS_PREF, false);

        private void CreateGUI()
        {
            var layout = InspectorLayout.Create(projectSettings: true);
            layout.style.flexGrow = 1;
            rootVisualElement.Add(layout);
            var controls = InspectorLayout.AddSection(layout, TITLE);
            var filters = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            controls.Add(filters);
            var summary = InspectorLayout.Hint("");
            controls.Add(summary);
            var scroll = InspectorLayout.AddSettingsScrollView(layout);
            var results = InspectorLayout.Create(projectSettings: true);
            scroll.Add(results);
            var currentScopes = Array.Empty<(AssetScope Scope, bool OwnerDestroyed)>();
            var currentEntries = Array.Empty<AssetScopeEntry>();
            var playing = EditorApplication.isPlaying;
            var liveLabels = new List<Action>();

            AddToggle(CAPTURE_STACKS_LABEL, AssetScopeRegistry.CaptureStackTraces, value =>
            {
                AssetScopeRegistry.CaptureStackTraces = value;
                EditorPrefs.SetBool(CAPTURE_STACKS_PREF, value);
            });
            AddToggle(SUSPECTS_ONLY_LABEL, _suspectsOnly, value =>
            {
                _suspectsOnly = value;
                Refresh(force: true);
            });
            AddToggle(BY_KEY_LABEL, _showByKey, value =>
            {
                _showByKey = value;
                Refresh(force: true);
            });
            filters.Add(InspectorLayout.ActionButton(PROFILER_LABEL,
                () => EditorApplication.ExecuteMenuItem(PROFILER_MENU_PATH)));
            var search = InspectorLayout.AlignField(new TextField("Search") { value = _search });
            search.RegisterValueChangedCallback(evt =>
            {
                _search = evt.newValue;
                Refresh(force: true);
            });
            controls.Add(search);

            layout.schedule.Execute(() => Refresh()).Every(REPAINT_INTERVAL_MILLISECONDS);
            Refresh(force: true);

            void AddToggle(string label, bool value, Action<bool> changed)
            {
                var toggle = new Toggle { text = label, value = value };
                toggle.AddToClassList("zagora-toggle");
                toggle.RegisterValueChangedCallback(evt => changed(evt.newValue));
                filters.Add(toggle);
            }

            void Refresh(bool force = false)
            {
                var scopes = AssetScopeRegistry.All.Where(Matches).ToArray();
                var scopeState = scopes.Select(scope => (scope, scope.IsOwnerDestroyed)).ToArray();
                var entries = scopes.SelectMany(scope => scope.Entries).ToArray();
                var isPlaying = EditorApplication.isPlaying;
                summary.text = string.Format(SUMMARY_FORMAT, scopes.Length, entries.Length,
                    scopeState.Count(state => state.IsOwnerDestroyed));

                if (force || playing != isPlaying || !currentScopes.SequenceEqual(scopeState) ||
                    !currentEntries.SequenceEqual(entries))
                {
                    currentScopes = scopeState;
                    currentEntries = entries;
                    playing = isPlaying;
                    liveLabels.Clear();
                    results.Clear();

                    if (scopes.Length == 0)
                        results.Add(new HelpBox(playing ? EMPTY_PLAYING_HELP : EMPTY_EDIT_HELP, HelpBoxMessageType.Info));
                    else if (!playing)
                        results.Add(new HelpBox(EDIT_MODE_HELP, HelpBoxMessageType.Warning));

                    if (_showByKey)
                        DrawByKey(results, entries);
                    else
                        foreach (var scope in scopes)
                            DrawScope(results, scope, liveLabels);
                }

                foreach (var update in liveLabels)
                    update();
            }
        }

        private bool Matches(AssetScope scope)
        {
            if (_suspectsOnly && !scope.IsOwnerDestroyed)
                return false;

            if (string.IsNullOrEmpty(_search))
                return true;

            return Contains(scope.Name) || scope.Entries.Any(entry => Contains(DescribeKey(entry.Key)));
        }

        private bool Contains(string text)
            => text != null && text.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;

        private void DrawScope(VisualElement parent, AssetScope scope, List<Action> liveLabels)
        {
            var section = InspectorLayout.AddSection(parent, "Scope");
            var foldout = new Foldout { value = _expandedScopes.Contains(scope) };
            liveLabels.Add(() => foldout.text = string.Format(SCOPE_HEADER_FORMAT, scope.Name, scope.HandleCount,
                Time.realtimeSinceStartup - scope.CreatedAt));
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target != foldout)
                    return;

                if (evt.newValue)
                    _expandedScopes.Add(scope);
                else
                    _expandedScopes.Remove(scope);
            });
            section.Add(foldout);
            if (scope.IsOwnerDestroyed)
                section.Add(new HelpBox(OWNER_DESTROYED_LABEL, HelpBoxMessageType.Error));
            else if (scope.Owner != null)
            {
                var owner = new ObjectField("Owner") { value = scope.Owner, allowSceneObjects = true };
                owner.SetEnabled(false);
                section.Add(InspectorLayout.AlignField(owner));
            }
            else
                section.Add(InspectorLayout.Hint(NO_OWNER_LABEL));

            foreach (var entry in scope.Entries)
                DrawEntry(foldout, entry, liveLabels);
        }

        private void DrawEntry(VisualElement parent, AssetScopeEntry entry, List<Action> liveLabels)
        {
            var label = InspectorLayout.Hint("");
            liveLabels.Add(() =>
            {
                var valid = entry.Handle.IsValid();
                var status = valid ? entry.Handle.Status.ToString() : RELEASED_STATUS;
                var progress = valid ? entry.Handle.PercentComplete : 0f;
                label.text = string.Format(ENTRY_FORMAT, DescribeKey(entry.Key), entry.AssetType.Name, status,
                    progress, entry.IsInstance ? INSTANCE_SUFFIX : string.Empty, Time.realtimeSinceStartup - entry.LoadedAt);
            });
            parent.Add(label);
            if (string.IsNullOrEmpty(entry.StackTrace))
                return;

            var stack = new Foldout { text = LOAD_STACK_LABEL, value = _expandedStacks.Contains(entry) };
            var text = new TextField { value = entry.StackTrace, multiline = true, isReadOnly = true };
            text.style.height = STACK_HEIGHT;
            stack.Add(text);
            stack.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue)
                    _expandedStacks.Add(entry);
                else
                    _expandedStacks.Remove(entry);
            });
            parent.Add(stack);
        }

        private static void DrawByKey(VisualElement parent, IEnumerable<AssetScopeEntry> entries)
        {
            var counts = entries.GroupBy(entry => DescribeKey(entry.Key))
                .Select(group => (Key: group.Key, Count: group.Count()))
                .OrderByDescending(pair => pair.Count)
                .ThenBy(pair => pair.Key, StringComparer.Ordinal);

            foreach (var (key, count) in counts)
                parent.Add(InspectorLayout.Hint(string.Format(KEY_COUNT_FORMAT, key, count)));
        }

        private static string DescribeKey(string key)
        {
            if (key == null || key.Length != GUID_LENGTH)
                return key;

            var path = AssetDatabase.GUIDToAssetPath(key);
            return string.IsNullOrEmpty(path) ? key : path;
        }
    }
}
