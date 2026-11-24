using UnityEngine;

namespace MossUnity
{
    /// <summary>Optional Unity clock adapter for a code-first MossSystemRegistry.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Moss/System Runner")]
    public sealed class MossSystemRunner : MonoBehaviour
    {
        [SerializeField] private bool useUnscaledDeltaTime;
        private MossSystemRegistry registry;

        public MossSystemRegistry Registry
        {
            get
            {
                if (registry == null) registry = new MossSystemRegistry();
                return registry;
            }
        }

        private void Start()
        {
            if (!Registry.IsInitialized) Registry.Initialize();
        }

        private void Update()
        {
            if (registry == null || !registry.IsInitialized) return;
            registry.Update(useUnscaledDeltaTime ? Time.unscaledDeltaTime : Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (registry != null) registry.Dispose();
            registry = null;
        }
    }
}
