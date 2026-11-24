using System;
using MossUnity.Interop;

namespace MossUnity
{
    public enum MossJsonType
    {
        Null = 0,
        Boolean = 1,
        Number = 2,
        String = 3,
        Array = 4,
        Object = 5
    }

    /// <summary>Owns a parsed document backed by Moss's SIMDJson class.</summary>
    public sealed class MossJsonDocument : IDisposable
    {
        private ulong handle;
        private readonly int runtimeGeneration;
        private bool disposed;

        private MossJsonDocument(ulong nativeHandle)
        {
            handle = nativeHandle;
            runtimeGeneration = MossRuntime.Generation;
        }

        public static MossJsonDocument Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            MossResult required = MossRuntime.RequireFeature(MossFeature.Json);
            if (!required.Success) throw new InvalidOperationException(required.Message);
            ulong nativeHandle = MossNative.JsonParse(MossNative.Utf8Z(json));
            if (nativeHandle == 0) throw new FormatException(MossNative.LastError());
            return new MossJsonDocument(nativeHandle);
        }

        public MossJsonType Type
        {
            get
            {
                EnsureAlive();
                int type = MossNative.JsonGetType(handle);
                if (type < 0)
                    throw new InvalidOperationException("Unable to read the native JSON document type: " + MossNative.LastError());
                return (MossJsonType)type;
            }
        }

        public int ArrayCount
        {
            get
            {
                EnsureAlive();
                int count = MossNative.JsonGetArrayCount(handle);
                if (count < 0)
                    throw new InvalidOperationException("ArrayCount is only available when the JSON root value is an array.");
                return count;
            }
        }
        public string ToJson() { EnsureAlive(); return MossNative.ReadUtf8((buffer, capacity) => MossNative.JsonGetDump(handle, buffer, capacity)); }

        public bool TryGetNumber(string key, out double value)
        {
            EnsureAlive();
            if (key == null) throw new ArgumentNullException(nameof(key));
            return MossNative.JsonTryGetNumber(handle, MossNative.Utf8Z(key), out value) != 0;
        }

        public bool TryGetBoolean(string key, out bool value)
        {
            EnsureAlive();
            if (key == null) throw new ArgumentNullException(nameof(key));
            int nativeValue;
            bool found = MossNative.JsonTryGetBoolean(handle, MossNative.Utf8Z(key), out nativeValue) != 0;
            value = nativeValue != 0;
            return found;
        }

        public bool TryGetString(string key, out string value)
        {
            EnsureAlive();
            if (key == null) throw new ArgumentNullException(nameof(key));
            byte[] keyUtf8 = MossNative.Utf8Z(key);
            int required = MossNative.JsonGetString(handle, keyUtf8, null, 0);
            if (required <= 0) { value = null; return false; }
            byte[] buffer = new byte[required];
            int written = MossNative.JsonGetString(handle, keyUtf8, buffer, buffer.Length);
            value = Decode(buffer, written);
            return written > 0;
        }

        public bool TryGetRawValue(string key, out string json)
        {
            EnsureAlive();
            if (key == null) throw new ArgumentNullException(nameof(key));
            int required = MossNative.JsonGetFieldDump(handle, MossNative.Utf8Z(key), null, 0);
            if (required <= 0) { json = null; return false; }
            byte[] buffer = new byte[required];
            int written = MossNative.JsonGetFieldDump(handle, MossNative.Utf8Z(key), buffer, buffer.Length);
            json = Decode(buffer, written);
            return written > 0;
        }

        public bool TryGetArrayItem(int index, out string json)
        {
            EnsureAlive();
            int required = MossNative.JsonGetArrayItemDump(handle, index, null, 0);
            if (required <= 0) { json = null; return false; }
            byte[] buffer = new byte[required];
            int written = MossNative.JsonGetArrayItemDump(handle, index, buffer, buffer.Length);
            json = Decode(buffer, written);
            return written > 0;
        }

        public void Dispose()
        {
            if (disposed) return;
            if (handle != 0)
            {
                try { MossNative.JsonDestroy(handle); }
                catch (DllNotFoundException) { }
                catch (EntryPointNotFoundException) { }
                handle = 0;
            }
            disposed = true;
            GC.SuppressFinalize(this);
        }

        ~MossJsonDocument()
        {
            try { Dispose(); } catch { /* Never allow exceptions to escape a finalizer. */ }
        }

        private static string Decode(byte[] buffer, int written)
        {
            if (buffer == null || written <= 0) return null;
            int length = Math.Min(buffer.Length, written);
            if (length > 0 && buffer[length - 1] == 0) --length;
            return System.Text.Encoding.UTF8.GetString(buffer, 0, length);
        }

        private void EnsureAlive()
        {
            if (disposed || handle == 0) throw new ObjectDisposedException(nameof(MossJsonDocument));
            if (!MossRuntime.IsInitialized || runtimeGeneration != MossRuntime.Generation)
                throw new InvalidOperationException("MossRuntime has been shut down or reinitialised; this JSON handle is no longer valid.");
        }
    }
}
