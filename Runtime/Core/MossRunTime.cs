using System;
using MossUnity.Interop;
using UnityEngine;

namespace MossUnity
{
    /// <summary>
    /// Explicit, code-first lifecycle for the native Moss bridge. This API does not
    /// require a GameObject, MonoBehaviour, ScriptableObject or scene to exist.
    /// </summary>
    public static class MossRuntime
    {
        private static readonly object Gate = new object();
        private static MossRuntimeState state = MossRuntimeState.Uninitialized;
        private static MossRuntimeOptions options = new MossRuntimeOptions();
        private static MossFeature features;
        private static string nativeVersion = string.Empty;
        private static int nativeAbi;
        private static int generation;

        internal static int Generation { get { lock (Gate) return generation; } }
        public static MossRuntimeState State { get { lock (Gate) return state; } }
        public static bool IsInitialized { get { lock (Gate) return state == MossRuntimeState.Ready; } }
        public static MossFeature AvailableFeatures { get { lock (Gate) return features; } }
        public static string NativeVersion { get { lock (Gate) return nativeVersion; } }
        public static int NativeAbiVersion { get { lock (Gate) return nativeAbi; } }
        public static MossRuntimeOptions Options { get { lock (Gate) return options; } }

        public static event Action Initialized;
        public static event Action ShutdownCompleted;
        public static event Action<MossResult> InitializationFailed;

        public static void SetOptions(MossRuntimeOptions runtimeOptions)
        {
            lock (Gate)
            {
                if (state == MossRuntimeState.Ready || state == MossRuntimeState.Initializing)
                    throw new InvalidOperationException("Moss runtime options cannot change while the runtime is active.");
                options = runtimeOptions ?? new MossRuntimeOptions();
            }
        }

        public static MossResult Initialize()
        {
            lock (Gate)
            {
                if (state == MossRuntimeState.Ready) return MossResult.Ok();
                if (state == MossRuntimeState.Initializing || state == MossRuntimeState.ShuttingDown)
                    return MossResult.Fail(MossResultCode.NativeInitialisationFailed, "Moss runtime is already changing state.");
                state = MossRuntimeState.Initializing;
            }

            MossResult result;
            try
            {
                nativeAbi = MossNative.GetAbiVersion();
                if (nativeAbi != MossNative.ExpectedAbiVersion)
                {
                    result = MossResult.Fail(MossResultCode.AbiMismatch,
                        "MossUnity native ABI mismatch. Managed package expects " + MossNative.ExpectedAbiVersion + " but library reports " + nativeAbi + ".");
                }
                else if (MossNative.Initialize() == 0)
                {
                    result = MossResult.Fail(MossResultCode.NativeInitialisationFailed, MossNative.LastError());
                }
                else
                {
                    nativeVersion = MossNative.ReadUtf8(MossNative.GetVersion);
                    features = (MossFeature)MossNative.GetFeatureMask();
                    result = MossResult.Ok();
                }
            }
            catch (DllNotFoundException exception)
            {
                result = MossResult.Fail(MossResultCode.NativeLibraryUnavailable, "MossUnityNative was not found. Build the C++17 bridge and install it under the correct Unity Plugins platform folder. " + exception.Message);
            }
            catch (EntryPointNotFoundException exception)
            {
                result = MossResult.Fail(MossResultCode.AbiMismatch, "MossUnityNative is missing a required C ABI entry point. Rebuild and install the matching native bridge. " + exception.Message);
            }
            catch (BadImageFormatException exception)
            {
                result = MossResult.Fail(MossResultCode.NativeLibraryUnavailable, "MossUnityNative has the wrong architecture or binary format for this Unity player. " + exception.Message);
            }
            catch (Exception exception)
            {
                result = MossResult.Fail(MossResultCode.NativeInitialisationFailed, exception.Message);
            }

            lock (Gate)
            {
                state = result.Success ? MossRuntimeState.Ready :
                    result.Code == MossResultCode.NativeLibraryUnavailable ? MossRuntimeState.Unavailable : MossRuntimeState.Failed;
                if (result.Success) generation++;
                if (!result.Success) features = MossFeature.None;
            }

            if (result.Success) Initialized?.Invoke();
            else
            {
                if (options == null || options.EnableDiagnostics) Debug.LogWarning("MossUnity: " + result);
                InitializationFailed?.Invoke(result);
            }
            return result;
        }

        public static void Shutdown()
        {
            bool shouldShutdown;
            lock (Gate)
            {
                shouldShutdown = state == MossRuntimeState.Ready || state == MossRuntimeState.Failed;
                if (!shouldShutdown)
                {
                    if (state != MossRuntimeState.Initializing) state = MossRuntimeState.Uninitialized;
                    return;
                }
                state = MossRuntimeState.ShuttingDown;
                generation++;
            }

            try { MossNative.Shutdown(); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException exception) { Debug.LogWarning("MossUnity shutdown entry point missing: " + exception.Message); }

            lock (Gate)
            {
                state = MossRuntimeState.Uninitialized;
                features = MossFeature.None;
                nativeVersion = string.Empty;
                nativeAbi = 0;
            }
            ShutdownCompleted?.Invoke();
        }

        public static bool HasFeature(MossFeature feature)
        {
            lock (Gate) return state == MossRuntimeState.Ready && (features & feature) == feature;
        }

        public static MossResult RequireFeature(MossFeature feature)
        {
            if (!IsInitialized)
                return MossResult.Fail(MossResultCode.RuntimeNotInitialised, "Initialise MossRuntime before requesting native services.");
            if (!HasFeature(feature))
                return MossResult.Fail(MossResultCode.NativeOperationFailed, "The installed MossUnityNative build does not expose feature " + feature + ".");
            return MossResult.Ok();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Clear native handles from the previous play session when the native library
            // is present. Shutdown is guarded so a missing plugin never blocks Unity startup.
            try { Shutdown(); } catch { }
            lock (Gate)
            {
                state = MossRuntimeState.Uninitialized;
                generation++;
                features = MossFeature.None;
                nativeVersion = string.Empty;
                nativeAbi = 0;
                options = new MossRuntimeOptions();
                Initialized = null;
                ShutdownCompleted = null;
                InitializationFailed = null;
            }
        }
    }
}
