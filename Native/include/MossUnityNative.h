#pragma once

#include <stdint.h>

#if defined(_WIN32)
#  if defined(MOSSUNITY_NATIVE_BUILD)
#    define MOSSUNITY_API __declspec(dllexport)
#  else
#    define MOSSUNITY_API __declspec(dllimport)
#  endif
#else
#  define MOSSUNITY_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

#define MOSSUNITY_NATIVE_ABI_VERSION 1

enum MossUnityNativeFeature
{
    MOSSUNITY_FEATURE_CORE  = 1ull << 0,
    MOSSUNITY_FEATURE_TIMER = 1ull << 1,
    MOSSUNITY_FEATURE_JSON  = 1ull << 2
};

/* Bridge lifecycle and diagnostics. Return values are int32_t, not C++ bool. */
MOSSUNITY_API int32_t MossUnity_GetAbiVersion(void);
MOSSUNITY_API int32_t MossUnity_GetVersion(char *buffer, int32_t capacity);
MOSSUNITY_API int32_t MossUnity_Initialize(void);
MOSSUNITY_API void    MossUnity_Shutdown(void);
MOSSUNITY_API uint64_t MossUnity_GetFeatureMask(void);
MOSSUNITY_API int32_t MossUnity_GetLastError(char *buffer, int32_t capacity);

/* Moss::Timer wrapper. A return value of 1 means a timer elapsed during Update. */
MOSSUNITY_API uint64_t MossUnity_TimerCreate(float durationSeconds, int32_t repeat);
MOSSUNITY_API void     MossUnity_TimerDestroy(uint64_t handle);
MOSSUNITY_API int32_t  MossUnity_TimerUpdate(uint64_t handle, float deltaTime);
MOSSUNITY_API int32_t  MossUnity_TimerStop(uint64_t handle);
MOSSUNITY_API int32_t  MossUnity_TimerReset(uint64_t handle);
MOSSUNITY_API int32_t  MossUnity_TimerPause(uint64_t handle);
MOSSUNITY_API int32_t  MossUnity_TimerResume(uint64_t handle);
MOSSUNITY_API int32_t  MossUnity_TimerIsRunning(uint64_t handle);
MOSSUNITY_API int32_t  MossUnity_TimerIsPaused(uint64_t handle);
MOSSUNITY_API float    MossUnity_TimerGetRemaining(uint64_t handle);

/* Moss::SIMDJson wrapper. String outputs are UTF-8 and include a null terminator. */
MOSSUNITY_API uint64_t MossUnity_JsonParse(const char *jsonUtf8);
MOSSUNITY_API void     MossUnity_JsonDestroy(uint64_t handle);
MOSSUNITY_API int32_t  MossUnity_JsonGetType(uint64_t handle);
MOSSUNITY_API int32_t  MossUnity_JsonGetDump(uint64_t handle, char *buffer, int32_t capacity);
MOSSUNITY_API int32_t  MossUnity_JsonTryGetNumber(uint64_t handle, const char *keyUtf8, double *outValue);
MOSSUNITY_API int32_t  MossUnity_JsonTryGetBoolean(uint64_t handle, const char *keyUtf8, int32_t *outValue);
MOSSUNITY_API int32_t  MossUnity_JsonGetString(uint64_t handle, const char *keyUtf8, char *buffer, int32_t capacity);
MOSSUNITY_API int32_t  MossUnity_JsonGetFieldDump(uint64_t handle, const char *keyUtf8, char *buffer, int32_t capacity);
MOSSUNITY_API int32_t  MossUnity_JsonGetArrayCount(uint64_t handle);
MOSSUNITY_API int32_t  MossUnity_JsonGetArrayItemDump(uint64_t handle, int32_t index, char *buffer, int32_t capacity);

#ifdef __cplusplus
}
#endif
