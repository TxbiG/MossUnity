#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace UnityMoss.Editor
{
    public sealed class MossPhysicsDebugger : EditorWindow
    {
        private MossPhysicsWorld world;
        private bool showWorldSettings = true;
        [MenuItem("Window/UnityMoss/Physics Debugger")]
        private static void Open() => GetWindow<MossPhysicsDebugger>("Moss Physics");
        private void OnEnable() { EditorApplication.update += Repaint; }
        private void OnDisable() { EditorApplication.update -= Repaint; }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("UnityMoss Physics Debugger", EditorStyles.boldLabel);
            world = (MossPhysicsWorld)EditorGUILayout.ObjectField("World", world, typeof(MossPhysicsWorld), true);
            if (world == null) world = FindObjectOfType<MossPhysicsWorld>();
            if (world == null) { EditorGUILayout.HelpBox("Add a MossPhysicsWorld to the scene.", MessageType.Info); return; }
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.Toggle("Native runtime", world.IsCreated);
                EditorGUILayout.LongField("Total bodies", world.BodyCount);
                EditorGUILayout.LongField("Active bodies", world.ActiveBodyCount);
            }
            showWorldSettings = EditorGUILayout.Foldout(showWorldSettings, "World configuration", true);
            if (showWorldSettings) EditorGUILayout.Vector3Field("Gravity", world.Gravity);
            EditorGUILayout.HelpBox("This window reports aggregate native-world counters. Per-contact and broadphase visualisation can be added through a future native debug-draw buffer.", MessageType.None);
        }
    }
}
#endif
