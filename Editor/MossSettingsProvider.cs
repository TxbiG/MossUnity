using System.IO;
using UnityEditor;
using UnityEngine;

namespace MossUnity.Editor
{
    internal sealed class MossSettingsProvider : SettingsProvider
    {
        private const string SettingsPath = "Project/Moss";

        private MossSettingsProvider() : base(SettingsPath, SettingsScope.Project) { }

        [SettingsProvider]
        public static SettingsProvider CreateProvider()
        {
            return new MossSettingsProvider
            {
                label = "Moss",
                keywords = new System.Collections.Generic.HashSet<string>(new[] { "Moss", "Native", "C++", "CMake", "Plugin" })
            };
        }

        public override void OnGUI(string searchContext)
        {
            EditorGUILayout.LabelField("Moss Unity Integration", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("MossUnity connects to the Moss C++17 Framework through MossUnityNative. MossSharp is not used.", MessageType.Info);
            EditorGUILayout.LabelField("Managed ABI", "1");
            EditorGUILayout.LabelField("Native features in this release", "Core, Timer, JSON");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Native library status", EditorStyles.boldLabel);
            string[] guids = AssetDatabase.FindAssets("MossUnityNative");
            bool found = false;
            for (int i = 0; i < guids.Length; ++i)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (Path.GetFileName(path).StartsWith("MossUnityNative"))
                {
                    EditorGUILayout.LabelField(path);
                    found = true;
                }
            }
            if (!found)
                EditorGUILayout.HelpBox("No imported MossUnityNative binary was found. Build Native~/ with CMake and copy the library into the correct Runtime/Plugins platform folder.", MessageType.Warning);

            EditorGUILayout.Space();
            if (GUILayout.Button("Open Native Build Documentation"))
            {
                string documentation = Path.GetFullPath(Path.Combine(Application.dataPath, "../Packages/com.txbig.moss-unity/Documentation~/NativeBuild.md"));
                if (File.Exists(documentation)) EditorUtility.OpenWithDefaultApp(documentation);
                else EditorUtility.DisplayDialog("MossUnity", "Open Documentation~/NativeBuild.md in the package folder.", "OK");
            }
        }
    }
}
