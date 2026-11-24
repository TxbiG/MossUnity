using UnityEditor;
using UnityEngine;

namespace MossUnity.Editor
{
    internal static class MossMenuItems
    {
        [MenuItem("Tools/Moss/Open Project Settings")]
        private static void OpenSettings()
        {
            SettingsService.OpenProjectSettings("Project/Moss");
        }

        [MenuItem("Tools/Moss/Check Native Runtime", true)]
        private static bool CanCheckRuntime() { return Application.isPlaying; }

        [MenuItem("Tools/Moss/Check Native Runtime")]
        private static void CheckRuntime()
        {
            MossResult result = MossRuntime.Initialize();
            string message = result.Success
                ? "Moss native bridge " + MossRuntime.NativeVersion + " (ABI " + MossRuntime.NativeAbiVersion + ")\nFeatures: " + MossRuntime.AvailableFeatures
                : result.ToString();
            EditorUtility.DisplayDialog("Moss Native Runtime", message, "OK");
        }
    }
}
