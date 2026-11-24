using System;

namespace MossUnity
{
    [Flags]
    public enum MossFeature : ulong
    {
        None = 0,
        Core = 1UL << 0,
        Timer = 1UL << 1,
        Json = 1UL << 2,
        Platform = 1UL << 3,
        Input = 1UL << 4,
        Physics = 1UL << 5,
        Audio = 1UL << 6,
        Navigation = 1UL << 7,
        Networking = 1UL << 8,
        Rendering = 1UL << 9,
        XR = 1UL << 10
    }

    public enum MossRuntimeState
    {
        Uninitialized,
        Initializing,
        Ready,
        Unavailable,
        Failed,
        ShuttingDown
    }

    public enum MossResultCode
    {
        Ok = 0,
        NativeLibraryUnavailable = 1,
        AbiMismatch = 2,
        NativeInitialisationFailed = 3,
        InvalidArgument = 4,
        NativeOperationFailed = 5,
        RuntimeNotInitialised = 6
    }

    public struct MossResult
    {
        public readonly bool Success;
        public readonly MossResultCode Code;
        public readonly string Message;

        public MossResult(bool success, MossResultCode code, string message)
        {
            Success = success;
            Code = code;
            Message = message ?? string.Empty;
        }

        public static MossResult Ok()
        {
            return new MossResult(true, MossResultCode.Ok, string.Empty);
        }

        public static MossResult Fail(MossResultCode code, string message)
        {
            return new MossResult(false, code, message);
        }

        public override string ToString()
        {
            return Success ? "Success" : Code + ": " + Message;
        }
    }

    [Serializable]
    public sealed class MossRuntimeOptions
    {
        public bool EnableDiagnostics = true;
    }

}

