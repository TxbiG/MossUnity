using System;
using System.Collections.Generic;

namespace MossUnity
{
    /// <summary>
    /// Priority-ordered system registry for code-only game/application logic.
    /// Register and tick it from any C# entry point; a MonoBehaviour is optional.
    /// </summary>
    public sealed class MossSystemRegistry : IDisposable
    {
        private sealed class Entry
        {
            public IMossSystem System;
            public int Priority;
            public long Order;
            public bool Initialized;
        }

        private readonly List<Entry> entries = new List<Entry>();
        private long nextOrder;
        private bool initialized;
        private bool updating;
        private bool disposed;

        public int Count { get { return entries.Count; } }
        public bool IsInitialized { get { return initialized; } }

        public void Register(IMossSystem system, int priority = 0)
        {
            EnsureAlive();
            if (system == null) throw new ArgumentNullException(nameof(system));
            if (updating) throw new InvalidOperationException("Systems cannot be registered during Update.");
            for (int i = 0; i < entries.Count; ++i)
                if (ReferenceEquals(entries[i].System, system)) throw new InvalidOperationException("System is already registered.");
            Entry entry = new Entry { System = system, Priority = priority, Order = nextOrder++ };
            entries.Add(entry);
            Sort();
            if (initialized)
            {
                try
                {
                    system.Initialize(new MossSystemContext(MossRuntime.Options));
                    entry.Initialized = true;
                }
                catch
                {
                    entries.Remove(entry);
                    throw;
                }
            }
        }

        public bool Unregister(IMossSystem system)
        {
            EnsureAlive();
            if (updating) throw new InvalidOperationException("Systems cannot be unregistered during Update.");
            for (int i = 0; i < entries.Count; ++i)
            {
                if (!ReferenceEquals(entries[i].System, system)) continue;
                Entry entry = entries[i];
                entries.RemoveAt(i);
                if (entry.Initialized) entry.System.Shutdown();
                return true;
            }
            return false;
        }

        public void Initialize()
        {
            EnsureAlive();
            if (initialized) return;
            MossSystemContext context = new MossSystemContext(MossRuntime.Options);
            int count = 0;
            try
            {
                for (; count < entries.Count; ++count)
                {
                    entries[count].System.Initialize(context);
                    entries[count].Initialized = true;
                }
                initialized = true;
            }
            catch
            {
                for (int i = count - 1; i >= 0; --i)
                {
                    try { entries[i].System.Shutdown(); } catch { }
                    entries[i].Initialized = false;
                }
                throw;
            }
        }

        public void Update(float deltaTime)
        {
            EnsureAlive();
            if (!initialized) throw new InvalidOperationException("Initialise the MossSystemRegistry before updating it.");
            if (updating) throw new InvalidOperationException("Recursive MossSystemRegistry.Update is not supported.");
            if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            updating = true;
            try
            {
                for (int i = 0; i < entries.Count; ++i)
                    if (entries[i].Initialized) entries[i].System.Update(deltaTime);
            }
            finally { updating = false; }
        }

        public void Shutdown()
        {
            if (disposed) return;
            if (updating) throw new InvalidOperationException("The registry cannot shut down during Update.");
            Exception firstException = null;
            for (int i = entries.Count - 1; i >= 0; --i)
            {
                if (!entries[i].Initialized) continue;
                try { entries[i].System.Shutdown(); }
                catch (Exception exception) { if (firstException == null) firstException = exception; }
                finally { entries[i].Initialized = false; }
            }
            initialized = false;
            if (firstException != null) throw new InvalidOperationException("One or more Moss systems failed during shutdown.", firstException);
        }

        public void Dispose()
        {
            if (disposed) return;
            try { Shutdown(); }
            finally
            {
                entries.Clear();
                disposed = true;
            }
        }

        private void Sort()
        {
            entries.Sort((a, b) =>
            {
                int priority = a.Priority.CompareTo(b.Priority);
                return priority != 0 ? priority : a.Order.CompareTo(b.Order);
            });
        }

        private void EnsureAlive()
        {
            if (disposed) throw new ObjectDisposedException(nameof(MossSystemRegistry));
        }
    }
}
