using Commons.Editor;
using UnityEditor;
using UnityEngine.UIElements;

namespace Commons.Addressables.Editor
{
    [CustomEditor(typeof(ContentDeliverySettings))]
    internal sealed class ContentDeliverySettingsEditor : UnityEditor.Editor
    {
        public override bool UseDefaultMargins() => false;

        public override VisualElement CreateInspectorGUI()
        {
            var root = InspectorLayout.Create();
            var urls = InspectorLayout.AddSection(root, "Base URLs", "Zagora.ContentDelivery.BaseUrls");
            var environment = InspectorLayout.AddSection(root, "Environment", "Zagora.ContentDelivery.Environment");
            AddFields(urls, environment, serializedObject);
            return root;
        }

        internal static void AddFields(VisualElement urls, VisualElement environment, SerializedObject serializedObject)
        {
            AddUrl("liveUrl", "Live URL");
            AddUrl("developmentUrl", "Development URL");
            AddUrl("localUrl", "Local URL");
            AddEnvironment("editor", "Editor");
            AddEnvironment("developmentBuilds", "Development Builds");
            AddEnvironment("releaseBuilds", "Release Builds");

            void AddUrl(string path, string label)
                => urls.Add(InspectorLayout.Field(serializedObject.FindProperty(path), label));

            void AddEnvironment(string path, string label)
            {
                var property = serializedObject.FindProperty(path);
                var names = property.enumNames;
                environment.Add(InspectorLayout.EnumDropdown(property, label, index => names[index] switch
                {
                    nameof(ContentEnvironment.Local) => InspectorLayout.ActionTone.Info,
                    nameof(ContentEnvironment.Development) => InspectorLayout.ActionTone.Warning,
                    _ => null
                }));
            }
        }
    }
}
