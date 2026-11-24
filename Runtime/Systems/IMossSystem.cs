namespace MossUnity
{
    /// <summary>Code-first Moss system. It is deliberately not a MonoBehaviour.</summary>
    public interface IMossSystem
    {
        void Initialize(MossSystemContext context);
        void Update(float deltaTime);
        void Shutdown();
    }

    public sealed class MossSystemContext
    {
        public MossRuntimeOptions Options { get; private set; }
        public MossSystemContext(MossRuntimeOptions options) { Options = options ?? new MossRuntimeOptions(); }
    }
}
