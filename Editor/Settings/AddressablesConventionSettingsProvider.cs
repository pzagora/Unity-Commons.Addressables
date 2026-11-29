using System.Collections.Generic;
using System.Linq;
using Commons.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Commons.Addressables.Editor
{
    internal static class AddressablesConventionSettingsProvider
    {
        private const string LOG_SOURCE = "Addressables";
        private const string SETTINGS_PATH = "Project/zagora.dev/Commons Addressables";
        private const string SETTINGS_LABEL = "Commons Addressables";
        private const string MENU_PATH = "Tools/Commons/Addressables Settings";

        private const string CONVENTIONS_HEADER = "Folder convention";
        private const string KEYS_HEADER = "Generated keys";
        private const string VALIDATION_HEADER = "Validation";

        private const string CONVENTIONS_HELP =
            "Any asset under <anything>/{0}/<Group>/... becomes addressable in group <Group>, with address " +
            "<Group>/<path below the group> (no extension) and label <Group>. The innermost '{0}' folder wins; " +
            "scripts and anything under Editor or Resources folders are skipped.";

        private const string KEYS_HELP =
            "Generates const string keys for every address and label. The path is a .cs file, or a folder to write " +
            "<Keys Class>.cs into. Put the file inside the assembly that uses the " +
            "keys (e.g. a folder covered by your game's .asmdef) - a file outside any .asmdef compiles into " +
            "Assembly-CSharp, which asmdef code can't reference. Leave the path empty to disable.";

        private const string APPLY_BUTTON = "Apply Conventions To All Assets";
        private const string GENERATE_BUTTON = "Generate Keys Now";
        private const string VALIDATE_BUTTON = "Validate Now";
        private const string APPLIED_FORMAT = "Folder convention applied: {0} entr(ies) changed.";
        private const string GENERATED_MESSAGE = "Keys generated.";
        private const string UNCHANGED_MESSAGE = "Keys are up to date (or no keys path is set).";

        private const string APPLY_CONVENTIONS_PROPERTY = "applyConventions";
        private const string CONVENTION_FOLDER_PROPERTY = "conventionFolder";
        private const string GENERATE_KEYS_PROPERTY = "generateKeys";
        private const string KEYS_PATH_PROPERTY = "keysPath";
        private const string KEYS_NAMESPACE_PROPERTY = "keysNamespace";
        private const string KEYS_CLASS_PROPERTY = "keysClass";
        private const string FORCE_PASCAL_CASE_PROPERTY = "forcePascalCaseClassNames";
        private const string FORCE_PASCAL_CASE_LABEL = "Force PascalCase Class Names";
        private const string FORCE_PASCAL_CASE_TOOLTIP =
            "Use PascalCase for generated root, group, and path classes. Constant names and address values stay unchanged.";
        private const string VALIDATE_ON_BUILD_PROPERTY = "validateOnBuild";
        private const string CHECK_DUPLICATES_PROPERTY = "checkDuplicateDependencies";
        private const string FAIL_BUILD_PROPERTY = "failBuildOnErrors";

        private const string REMOTE_GROUPS_HEADER = "Remote groups";
        private const string CATALOG_HEADER = "Catalog";
        private const string DELIVERY_HEADER = "Content delivery";
        private const string SETUP_HEADER = "Setup";
        private const string REMOTE_GROUPS_HELP =
            "Remote Only keeps every group on the CDN: the app downloads content when it needs it and keeps it in the " +
            "device cache until it changes there. Validation then fails builds that would put a group into the app, " +
            "except the groups listed below. Only builds are affected; in the Editor, Use Asset Database and Local " +
            "content keep working.";
        private const string DELIVERY_HELP =
            "Remote groups load from the base URL of the current environment: Live (released content), Development " +
            "(uploaded by builds) or Local (the project's ServerData folder in the Editor, or a configured URL). The Editor, " +
            "development builds and release builds each pick an environment; code can switch with ContentDelivery.Override " +
            "before Addressables initialises.";
        private const string NO_ADDRESSABLES_SETTINGS = "This project has no Addressables settings yet.";
        private const string NO_ASSET_WARNING =
            "No settings asset: remote content has no Live or Development URL. Create one and set this project's URLs.";
        private const string MISSING_URLS_FORMAT = "Set the {0} URL; remote content can't load from {0} without it.";
        private const string SETTINGS_ASSET_LABEL = "Settings Asset";
        private const string CREATE_BUTTON = "Create";
        private const string EDITOR_SOURCE_FORMAT = "The Editor loads remote content from {0} ({1}).";
        private const string CATALOG_HELP_FORMAT =
            "The remote catalog is catalog_{0}. Unversioned, every release overwrites it and all installed builds get the " +
            "newest content. Versioned (catalog_1, catalog_2, …), raise the version when content needs code that older " +
            "builds lack: they keep loading the last content of their version.";
        private const string SETUP_APPLIED = "The Addressables settings use Content Delivery (remote load path, remote catalog, catalog name and remote group timeouts).";
        private const string SETUP_MISSING =
            "The Addressables settings don't match Content Delivery yet: remote load path, remote catalog (paths, and on " +
            "with Remote Only), catalog name or remote group timeouts.";
        private const string APPLY_SETUP_BUTTON = "Apply Content Delivery Setup";
        private const string SETUP_APPLIED_FORMAT = "Content Delivery setup applied: {0} change(s).";
        private const string LOCAL_GROUPS_FORMAT = "Remote Only: these groups would be built into the app: {0}.";
        private const string MAKE_REMOTE_BUTTON = "Make All Groups Remote";
        private const string MADE_REMOTE_FORMAT = "{0} group(s) now build to and load from the remote paths.";
        private const string GROUP_SEPARATOR = ", ";

        private const string REMOTE_ONLY_PROPERTY = "remoteOnly";
        private const string VERSIONED_CATALOGS_PROPERTY = "versionedCatalogs";
        private const string CATALOG_VERSION_PROPERTY = "catalogVersion";
        private const string GROUPS_ALLOWED_IN_APP_PROPERTY = "groupsAllowedInApp";

        private static readonly string[] Keywords = { "Addressables", "Conventions", "Keys", "Validation", "Groups", "Content Delivery", "CDN" };

        [SettingsProvider]
        public static SettingsProvider Create()
            => new(SETTINGS_PATH, SettingsScope.Project)
            {
                label = SETTINGS_LABEL,
                activateHandler = (_, root) => Draw(root),
                keywords = new HashSet<string>(Keywords)
            };

        [MenuItem(MENU_PATH)]
        private static void Open()
            => SettingsService.OpenProjectSettings(SETTINGS_PATH);

        private static void Draw(VisualElement root)
        {
            root.Clear();
            var settings = AddressablesConventionSettings.instance;
            var serialized = new SerializedObject(settings);
            var scroll = InspectorLayout.AddSettingsScrollView(root);
            var layout = InspectorLayout.Create(projectSettings: true);
            scroll.Add(layout);

            var conventions = InspectorLayout.AddSection(layout, CONVENTIONS_HEADER);
            var conventionsHelp = InspectorLayout.Hint("");
            conventions.Add(conventionsHelp);
            conventions.Add(Checkbox(APPLY_CONVENTIONS_PROPERTY));
            conventions.Add(Field(CONVENTION_FOLDER_PROPERTY));
            conventions.Add(InspectorLayout.ActionButton(APPLY_BUTTON, () =>
                CommonsLog.Event(LOG_SOURCE, string.Format(APPLIED_FORMAT, AddressablesConventions.ApplyAll()))));

            var keys = InspectorLayout.AddSection(layout, KEYS_HEADER);
            keys.Add(InspectorLayout.Hint(KEYS_HELP));
            keys.Add(Checkbox(GENERATE_KEYS_PROPERTY));
            keys.Add(Field(KEYS_PATH_PROPERTY));
            keys.Add(Field(KEYS_NAMESPACE_PROPERTY));
            keys.Add(Field(KEYS_CLASS_PROPERTY));
            keys.Add(InspectorLayout.Checkbox(serialized.FindProperty(FORCE_PASCAL_CASE_PROPERTY),
                FORCE_PASCAL_CASE_LABEL, FORCE_PASCAL_CASE_TOOLTIP));
            keys.Add(InspectorLayout.ActionButton(GENERATE_BUTTON, () =>
                CommonsLog.Event(LOG_SOURCE, AddressableKeysGenerator.Generate() ? GENERATED_MESSAGE : UNCHANGED_MESSAGE)));

            var validation = InspectorLayout.AddSection(layout, VALIDATION_HEADER);
            validation.Add(Checkbox(VALIDATE_ON_BUILD_PROPERTY));
            validation.Add(Checkbox(CHECK_DUPLICATES_PROPERTY));
            validation.Add(Checkbox(FAIL_BUILD_PROPERTY));
            validation.Add(InspectorLayout.ActionButton(VALIDATE_BUTTON, () => AddressablesValidator.Validate(out _)));

            var delivery = InspectorLayout.AddSection(layout, DELIVERY_HEADER);
            delivery.Add(InspectorLayout.Hint(DELIVERY_HELP));
            var picker = InspectorLayout.AlignField(new ObjectField(SETTINGS_ASSET_LABEL)
                { objectType = typeof(ContentDeliverySettings), allowSceneObjects = false });
            picker.style.flexGrow = 1;
            picker.style.minWidth = 0;
            var create = InspectorLayout.ActionButton(CREATE_BUTTON, null);
            var pickerRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            pickerRow.Add(picker);
            pickerRow.Add(create);
            delivery.Add(pickerRow);
            var deliveryFields = new VisualElement();
            delivery.Add(deliveryFields);
            var deliveryWarning = new HelpBox("", HelpBoxMessageType.Warning);
            delivery.Add(deliveryWarning);
            var editorSource = InspectorLayout.Hint("");
            delivery.Add(editorSource);

            var remote = InspectorLayout.AddSection(layout, REMOTE_GROUPS_HEADER);
            remote.Add(InspectorLayout.Hint(REMOTE_GROUPS_HELP));
            remote.Add(Checkbox(REMOTE_ONLY_PROPERTY));
            var allowed = InspectorLayout.ArrayField(serialized.FindProperty(GROUPS_ALLOWED_IN_APP_PROPERTY));
            remote.Add(allowed);

            var catalog = InspectorLayout.AddSection(layout, CATALOG_HEADER);
            catalog.Add(Checkbox(VERSIONED_CATALOGS_PROPERTY));
            var catalogVersion = Field(CATALOG_VERSION_PROPERTY);
            catalog.Add(catalogVersion);
            var catalogHelp = InspectorLayout.Hint("");
            catalog.Add(catalogHelp);

            var setup = InspectorLayout.AddSection(layout, SETUP_HEADER);
            var setupStatus = new HelpBox();
            setup.Add(setupStatus);
            var apply = InspectorLayout.ActionButton(APPLY_SETUP_BUTTON, null, primary: true);
            setup.Add(apply);
            var localWarning = new HelpBox("", HelpBoxMessageType.Warning);
            setup.Add(localWarning);
            var makeRemote = InspectorLayout.ActionButton(MAKE_REMOTE_BUTTON, null);
            setup.Add(makeRemote);

            ContentDeliverySettings displayedAsset = null;
            create.clicked += () =>
            {
                ContentDeliveryRegistry.CreateAndActivate();
                Refresh();
            };
            apply.clicked += () =>
            {
                CommonsLog.Event(LOG_SOURCE, string.Format(SETUP_APPLIED_FORMAT, ContentDeliverySetup.Apply()));
                Refresh();
            };
            makeRemote.clicked += () =>
            {
                CommonsLog.Event(LOG_SOURCE, string.Format(MADE_REMOTE_FORMAT, ContentDeliverySetup.MakeGroupsRemote()));
                Refresh();
            };
            picker.RegisterValueChangedCallback(evt =>
            {
                ContentDeliveryRegistry.SetActive(evt.newValue as ContentDeliverySettings);
                Refresh();
            });
            layout.Bind(serialized);
            var keyOptions = GetKeyOptions();
            layout.TrackSerializedObjectValue(serialized, _ =>
            {
                settings.SaveSettings();
                var updatedOptions = GetKeyOptions();
                if (updatedOptions != keyOptions)
                {
                    keyOptions = updatedOptions;
                    AddressableKeysGenerator.Schedule();
                }
                Refresh();
            });
            layout.schedule.Execute(Refresh).Every(500);
            Refresh();

            Toggle Checkbox(string name) => InspectorLayout.Checkbox(serialized.FindProperty(name));
            PropertyField Field(string name) => InspectorLayout.Field(serialized.FindProperty(name));
            (bool, string, string, string, bool) GetKeyOptions() => (
                settings.CanGenerateKeys, settings.KeysPath, settings.KeysNamespace, settings.KeysClass,
                settings.ForcePascalCaseClassNames);

            void Refresh()
            {
                var active = ContentDeliveryRegistry.Active;
                if (displayedAsset != active)
                {
                    displayedAsset = active;
                    picker.SetValueWithoutNotify(active);
                    deliveryFields.Unbind();
                    deliveryFields.Clear();
                    if (active != null)
                    {
                        var deliverySerialized = new SerializedObject(active);
                        ContentDeliverySettingsEditor.AddFields(deliveryFields, deliveryFields, deliverySerialized);
                        deliveryFields.Bind(deliverySerialized);
                        deliveryFields.TrackSerializedObjectValue(deliverySerialized, _ => Refresh());
                    }
                }

                conventionsHelp.text = string.Format(CONVENTIONS_HELP, settings.ConventionFolder);
                SetVisible(create, active == null);
                var missingUrls = active == null
                    ? NO_ASSET_WARNING
                    : string.Join("\n", new[] { ContentEnvironment.Live, ContentEnvironment.Development }
                        .Where(environment => string.IsNullOrWhiteSpace(active.UrlFor(environment)))
                        .Select(environment => string.Format(MISSING_URLS_FORMAT, environment)));
                deliveryWarning.text = missingUrls;
                SetVisible(deliveryWarning, missingUrls.Length != 0);
                var environment = ContentDelivery.Environment;
                editorSource.text = string.Format(EDITOR_SOURCE_FORMAT, ContentDelivery.UrlFor(environment), environment);

                SetVisible(allowed, settings.RemoteOnly);
                SetVisible(catalogVersion, settings.VersionedCatalogs);
                catalogHelp.text = string.Format(CATALOG_HELP_FORMAT, ContentDeliverySetup.CatalogName);

                var hasSettings = ContentDeliverySetup.HasSettings;
                var isApplied = hasSettings && ContentDeliverySetup.IsApplied;
                setupStatus.text = !hasSettings ? NO_ADDRESSABLES_SETTINGS : isApplied ? SETUP_APPLIED : SETUP_MISSING;
                setupStatus.messageType = hasSettings && !isApplied ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info;
                SetVisible(apply, hasSettings && !isApplied);
                var localGroups = hasSettings && settings.RemoteOnly ? ContentDeliverySetup.LocalGroups() : null;
                var hasLocalGroups = localGroups?.Count > 0;
                if (hasLocalGroups)
                    localWarning.text = string.Format(LOCAL_GROUPS_FORMAT, string.Join(GROUP_SEPARATOR, localGroups.Select(group => group.Name)));
                SetVisible(localWarning, hasLocalGroups);
                SetVisible(makeRemote, hasLocalGroups);
            }
        }

        private static void SetVisible(VisualElement element, bool visible)
            => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
