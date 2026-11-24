# Building UnityMoss

## Requirements

- CMake 3.20 or newer.
- A C++17 compiler (MSVC, Clang or GCC).
- A local checkout of `TxbiG/Moss`, including its required submodules/dependencies.
- Unity 2022.3 LTS or newer for package import and runtime use.

## Desktop build

From the UnityMoss repository root:

```bash
cmake -S . -B build \
  -DMOSS_SOURCE_DIR=../Moss \
  -DUNITYMOSS_BUILD_SHARED=ON \
  -DUNITYMOSS_BUILD_TESTS=ON \
  -DCMAKE_BUILD_TYPE=Release
cmake --build build --config Release --parallel
ctest --test-dir build -C Release --output-on-failure
```

On Windows, use a Visual Studio generator or the default CMake generator and build with `--config Release`. On Linux/macOS, the shared library is `libUnityMoss.so` or `libUnityMoss.dylib`; on Windows it is `UnityMoss.dll`.

The CMake project adds Moss as a subdirectory and links the real `Moss::Moss` target. It disables optional renderer backends for the native physics adapter build. If your Moss checkout uses different build-option names or a different exported target alias, update the integration to match that checkout rather than substituting upstream Jolt symbols.

## Static build

For platforms that require static native linking (notably iOS):

```bash
cmake -S . -B build-ios \
  -DMOSS_SOURCE_DIR=../Moss \
  -DUNITYMOSS_BUILD_SHARED=OFF \
  -DUNITYMOSS_BUILD_TESTS=OFF \
  -DCMAKE_BUILD_TYPE=Release
cmake --build build-ios --config Release --parallel
```

This produces a static library. An iOS Unity project still needs the library imported with the appropriate Unity plugin settings and linked with the platform toolchain. The included CI workflow does not build iOS, Android or WebGL artifacts.

## Unity plugin placement

Copy built libraries into the appropriate folder under `Plugins/`:

| Platform | Destination | File |
|---|---|---|
| Windows x86_64 | `Plugins/Windows/x86_64/` | `UnityMoss.dll` |
| Linux x86_64 | `Plugins/Linux/x86_64/` | `libUnityMoss.so` |
| macOS | `Plugins/macOS/` | `libUnityMoss.dylib` |
| Android ARM64 | `Plugins/Android/arm64-v8a/` | `libUnityMoss.so` |
| iOS | `Plugins/iOS/` | static archive imported as a native plugin |

In Unity's Plugin Inspector, set the compatible platforms and CPU architecture. Ensure the plugin is enabled for the Editor platform you use as well as each build target.

## CI

`.github/workflows/native-build.yml` checks out UnityMoss and Moss, configures CMake, builds and runs the native smoke test on Windows, Linux and macOS. The workflow uploads build artifacts. It does not upload them into the Unity package automatically.

## Build validation note

A native build cannot succeed without the actual Moss checkout. Keep `MOSS_SOURCE_DIR` pointed at the source tree that your game/framework uses; do not vendor an unrelated upstream Jolt library or invent a compatibility layer around mismatched headers.
