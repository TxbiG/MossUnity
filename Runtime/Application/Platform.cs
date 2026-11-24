using UnityEngine;

namespace MossUnity
{

    public static class MossUnityPlatformInfo
    {
        public static RuntimePlatform Platform { get { return Application.platform; } }
        public static string OperatingSystem { get { return SystemInfo.operatingSystem; } }
        public static string DeviceModel { get { return SystemInfo.deviceModel; } }
        public static string Processor { get { return SystemInfo.processorType; } }
        public static int ProcessorCount { get { return SystemInfo.processorCount; } }
        public static int SystemMemoryMb { get { return SystemInfo.systemMemorySize; } }
        public static bool SupportsComputeShaders { get { return SystemInfo.supportsComputeShaders; } }
    }
    
}
