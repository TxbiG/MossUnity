using System;
using System.Runtime.InteropServices;
using System.Text;

namespace MossUnity.Interop
{
    /// <summary>Stable C ABI imports. No C++ types cross the managed/native boundary.</summary>
    internal static class MossNative
    {
        internal const string LibraryName = "MossUnityNative";
        internal const int ExpectedAbiVersion = 1;

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_GetAbiVersion")]
        internal static extern int GetAbiVersion();

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_GetVersion")]
        internal static extern int GetVersion([Out] byte[] buffer, int capacity);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_Initialize")]
        internal static extern int Initialize();

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_Shutdown")]
        internal static extern void Shutdown();

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_GetFeatureMask")]
        internal static extern ulong GetFeatureMask();

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_GetLastError")]
        internal static extern int GetLastError([Out] byte[] buffer, int capacity);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerCreate")]
        internal static extern ulong TimerCreate(float duration, int repeat);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerDestroy")]
        internal static extern void TimerDestroy(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerUpdate")]
        internal static extern int TimerUpdate(ulong handle, float deltaTime);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerStop")]
        internal static extern int TimerStop(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerReset")]
        internal static extern int TimerReset(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerPause")]
        internal static extern int TimerPause(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerResume")]
        internal static extern int TimerResume(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerIsRunning")]
        internal static extern int TimerIsRunning(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerIsPaused")]
        internal static extern int TimerIsPaused(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_TimerGetRemaining")]
        internal static extern float TimerGetRemaining(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonParse")]
        internal static extern ulong JsonParse([In] byte[] jsonUtf8);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonDestroy")]
        internal static extern void JsonDestroy(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonGetType")]
        internal static extern int JsonGetType(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonGetDump")]
        internal static extern int JsonGetDump(ulong handle, [Out] byte[] buffer, int capacity);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonTryGetNumber")]
        internal static extern int JsonTryGetNumber(ulong handle, [In] byte[] keyUtf8, out double value);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonTryGetBoolean")]
        internal static extern int JsonTryGetBoolean(ulong handle, [In] byte[] keyUtf8, out int value);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonGetString")]
        internal static extern int JsonGetString(ulong handle, [In] byte[] keyUtf8, [Out] byte[] buffer, int capacity);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonGetFieldDump")]
        internal static extern int JsonGetFieldDump(ulong handle, [In] byte[] keyUtf8, [Out] byte[] buffer, int capacity);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonGetArrayCount")]
        internal static extern int JsonGetArrayCount(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "MossUnity_JsonGetArrayItemDump")]
        internal static extern int JsonGetArrayItemDump(ulong handle, int index, [Out] byte[] buffer, int capacity);

        internal static byte[] Utf8Z(string value)
        {
            byte[] payload = Encoding.UTF8.GetBytes(value ?? string.Empty);
            byte[] result = new byte[payload.Length + 1];
            Buffer.BlockCopy(payload, 0, result, 0, payload.Length);
            return result;
        }

        internal static string ReadUtf8(Func<byte[], int, int> reader)
        {
            int required = reader(null, 0);
            if (required <= 0) return string.Empty;
            byte[] buffer = new byte[required];
            int written = reader(buffer, buffer.Length);
            if (written <= 0) return string.Empty;
            int length = Math.Min(written, buffer.Length);
            if (length > 0 && buffer[length - 1] == 0) --length;
            return Encoding.UTF8.GetString(buffer, 0, length);
        }

        internal static string LastError()
        {
            try { return ReadUtf8(GetLastError); }
            catch { return "The native bridge did not provide an error message."; }
        }
    }
}
