using UnityEngine;

namespace MossUnity
{
    /// <summary>Optional scene component that owns native runtime lifetime.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Moss/Runtime Host")]
    public sealed class MossRuntimeHost : MonoBehaviour
    {
        [SerializeField] private bool initializeOnAwake = true;
        [SerializeField] private bool shutdownOnApplicationQuit = true;
        [SerializeField] private bool persistAcrossScenes = true;

        private static MossRuntimeHost activeHost;

        private void Awake()
        {
            if (activeHost != null && activeHost != this)
            {
                Destroy(gameObject);
                return;
            }
            activeHost = this;
            if (persistAcrossScenes) DontDestroyOnLoad(gameObject);
            if (initializeOnAwake)
            {
                MossResult result = MossRuntime.Initialize();
                if (!result.Success) Debug.LogWarning("MossRuntimeHost: " + result, this);
            }
        }

        private void OnApplicationQuit()
        {
            if (shutdownOnApplicationQuit) MossRuntime.Shutdown();
        }

        private void OnDestroy()
        {
            if (activeHost == this) activeHost = null;
        }
    }
}
