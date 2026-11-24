using System;
using MossUnity.Interop;

namespace MossUnity
{
    /// <summary>A managed owner for the native Moss Timer class.</summary>
    public sealed class MossTimer : IDisposable
    {
        private ulong handle;
        private readonly int runtimeGeneration;
        private bool disposed;

        public event Action Elapsed;

        public MossTimer(float durationSeconds, bool repeat = false)
        {
            if (durationSeconds < 0f || float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds))
                throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            MossResult required = MossRuntime.RequireFeature(MossFeature.Timer);
            if (!required.Success) throw new InvalidOperationException(required.Message);
            handle = MossNative.TimerCreate(durationSeconds, repeat ? 1 : 0);
            if (handle == 0) throw new InvalidOperationException(MossNative.LastError());
            runtimeGeneration = MossRuntime.Generation;
        }

        public bool IsRunning { get { EnsureAlive(); return MossNative.TimerIsRunning(handle) != 0; } }
        public bool IsPaused { get { EnsureAlive(); return MossNative.TimerIsPaused(handle) != 0; } }
        public float RemainingSeconds { get { EnsureAlive(); return MossNative.TimerGetRemaining(handle); } }

        /// <summary>Advance this timer using the caller's chosen clock/delta time.</summary>
        public void Update(float deltaTime)
        {
            EnsureAlive();
            if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            int updateResult = MossNative.TimerUpdate(handle, deltaTime);
            if (updateResult < 0)
                throw new InvalidOperationException(MossNative.LastError());
            if (updateResult > 0)
                Elapsed?.Invoke();
        }

        public void Stop() { EnsureAlive(); RequireNativeSuccess(MossNative.TimerStop(handle), "stop"); }
        public void Reset() { EnsureAlive(); RequireNativeSuccess(MossNative.TimerReset(handle), "reset"); }
        public void Pause() { EnsureAlive(); RequireNativeSuccess(MossNative.TimerPause(handle), "pause"); }
        public void Resume() { EnsureAlive(); RequireNativeSuccess(MossNative.TimerResume(handle), "resume"); }

        public void Dispose()
        {
            if (disposed) return;
            if (handle != 0)
            {
                try { MossNative.TimerDestroy(handle); }
                catch (DllNotFoundException) { }
                catch (EntryPointNotFoundException) { }
                handle = 0;
            }
            disposed = true;
            GC.SuppressFinalize(this);
        }

        ~MossTimer()
        {
            try { Dispose(); } catch { /* Never allow exceptions to escape a finalizer. */ }
        }

        private static void RequireNativeSuccess(int result, string operation)
        {
            if (result == 0)
                throw new InvalidOperationException("Moss Timer " + operation + " failed: " + MossNative.LastError());
        }

        private void EnsureAlive()
        {
            if (disposed || handle == 0) throw new ObjectDisposedException(nameof(MossTimer));
            if (!MossRuntime.IsInitialized || runtimeGeneration != MossRuntime.Generation)
                throw new InvalidOperationException("MossRuntime has been shut down or reinitialised; this timer handle is no longer valid.");
        }
    }
}
