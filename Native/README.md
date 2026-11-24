# MossUnityNative

This directory contains the C++17 native bridge loaded by Unity's C# P/Invoke layer.

Build it by pointing CMake at the root of the user's Moss Framework checkout:

```bash
cmake -S . -B build -DMOSS_ROOT="/path/to/Moss" -DCMAKE_BUILD_TYPE=Release
cmake --build build --config Release
ctest --test-dir build --output-on-failure
```

The bridge currently uses the real header-only Moss classes in `Moss/Resources/Timer.h` and `Moss/Resources/Json.h` (`Timer` and `SIMDJson`). It deliberately does not include the broad `Moss/Moss.h` umbrella. The exported ABI is documented in `include/MossUnityNative.h`.

## Version and ABI

Bridge/package version: 0.2.1. Native ABI version: 1. The managed package verifies the ABI before initializing the bridge. Keep the version and ABI distinction: compatible implementation changes can update the package version without changing the C ABI.
