using System.IO;
using DNExtensions.Utilities;
using UnityEditor;
using UnityEngine;

namespace DNExtensions.Systems.EffectLibrary
{
    /// <summary>
    /// Menu item that opens the Effect Library settings, or creates them if there are none.
    /// </summary>
    internal static class SOEffectLibrarySettingsMenu
    {
        private const string SettingsPath = "Assets/Resources/EffectLibrarySettings.asset";

        [MenuItem(DNExtensionsMenu.Root + "Effect Library Settings")]
        private static void OpenSettings()
        {
            SOEffectLibrarySettings settings = SOEffectLibrarySettings.Instance;
            if (!settings)
            {
                bool shouldCreate = EditorUtility.DisplayDialog(
                    "Create Effect Library Settings?",
                    "No Effect Library Settings found. Create one now?\n\n" +
                    "It will be created at: " + SettingsPath + "\n\n" +
                    "Note: Must be in a Resources folder for runtime access.",
                    "Create", "Cancel");
                if (!shouldCreate) return;

                settings = CreateSettingsAsset();
            }

            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        private static SOEffectLibrarySettings CreateSettingsAsset()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath) ?? string.Empty);
            AssetDatabase.Refresh();

            var settings = ScriptableObject.CreateInstance<SOEffectLibrarySettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }
}
