#include "MossUnityNative.h"

// These are genuine header-only Moss Framework facilities. Keep this list narrow:
// Moss/Moss.h has global aliases that collide with Unity/other libraries, and not
// every optional Moss subsystem currently compiles as a standalone public header.
#include <Moss/Resources/Timer.h>
#include <Moss/Resources/Json.h>

#include <algorithm>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <memory>
#include <mutex>
#include <string>
#include <unordered_map>
#include <utility>

namespace
{
    constexpr const char *kBridgeVersion = "0.2.1";
    constexpr uint64_t kFeatures = MOSSUNITY_FEATURE_CORE | MOSSUNITY_FEATURE_TIMER | MOSSUNITY_FEATURE_JSON;

    struct TimerState
    {
        Timer timer;
        bool elapsed = false;

        TimerState(float duration, bool repeat)
            : timer(duration, repeat)
        {
            timer.setCallback([this]() { elapsed = true; });
        }
    };

    std::mutex gMutex;
    std::atomic<bool> gInitialized{false};
    uint64_t gNextHandle = 1;
    std::unordered_map<uint64_t, std::unique_ptr<TimerState>> gTimers;
    std::unordered_map<uint64_t, std::unique_ptr<SIMDJson>> gDocuments;
    thread_local std::string gLastError;

    void setError(const std::string &message)
    {
        gLastError = message;
    }

    int32_t copyUtf8(const std::string &value, char *buffer, int32_t capacity)
    {
        if (value.size() >= static_cast<size_t>(INT32_MAX))
        {
            setError("String exceeds the C ABI buffer limit.");
            return -1;
        }
        const int32_t required = static_cast<int32_t>(value.size() + 1);
        if (buffer == nullptr || capacity <= 0)
            return required;
        if (capacity < required)
        {
            setError("Output buffer is too small.");
            return -required;
        }
        std::memcpy(buffer, value.c_str(), static_cast<size_t>(required));
        return required;
    }

    uint64_t nextHandle()
    {
        uint64_t result = gNextHandle++;
        if (result == 0) result = gNextHandle++;
        return result;
    }

    TimerState *findTimer(uint64_t handle)
    {
        auto it = gTimers.find(handle);
        return it == gTimers.end() ? nullptr : it->second.get();
    }

    SIMDJson *findDocument(uint64_t handle)
    {
        auto it = gDocuments.find(handle);
        return it == gDocuments.end() ? nullptr : it->second.get();
    }

    const SIMDJson *findField(uint64_t handle, const char *key)
    {
        SIMDJson *document = findDocument(handle);
        if (document == nullptr || key == nullptr || document->type() != Type::Object)
            return nullptr;
        return document->find(key);
    }

    std::string dumpValue(const SIMDJson *value)
    {
        return value == nullptr ? std::string() : value->dump();
    }
}

extern "C"
{
    int32_t MossUnity_GetAbiVersion(void)
    {
        return MOSSUNITY_NATIVE_ABI_VERSION;
    }

    int32_t MossUnity_GetVersion(char *buffer, int32_t capacity)
    {
        return copyUtf8(kBridgeVersion, buffer, capacity);
    }

    int32_t MossUnity_Initialize(void)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        gInitialized.store(true, std::memory_order_release);
        gLastError.clear();
        return 1;
    }

    void MossUnity_Shutdown(void)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        gInitialized.store(false, std::memory_order_release);
        gTimers.clear();
        gDocuments.clear();
    }

    uint64_t MossUnity_GetFeatureMask(void)
    {
        return kFeatures;
    }

    int32_t MossUnity_GetLastError(char *buffer, int32_t capacity)
    {
        return copyUtf8(gLastError, buffer, capacity);
    }

    uint64_t MossUnity_TimerCreate(float durationSeconds, int32_t repeat)
    {
        if (!gInitialized.load(std::memory_order_acquire))
        {
            setError("MossUnity native bridge is not initialized.");
            return 0;
        }
        if (!std::isfinite(durationSeconds) || durationSeconds < 0.0f)
        {
            setError("Timer duration must be a finite, non-negative value.");
            return 0;
        }
        try
        {
            std::lock_guard<std::mutex> lock(gMutex);
            if (!gInitialized.load(std::memory_order_acquire))
            {
                setError("MossUnity native bridge was shut down while the timer was being created.");
                return 0;
            }
            const uint64_t handle = nextHandle();
            gTimers.emplace(handle, std::unique_ptr<TimerState>(new TimerState(durationSeconds, repeat != 0)));
            return handle;
        }
        catch (const std::exception &exception)
        {
            setError(exception.what());
            return 0;
        }
    }

    void MossUnity_TimerDestroy(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        gTimers.erase(handle);
    }

    int32_t MossUnity_TimerUpdate(uint64_t handle, float deltaTime)
    {
        if (!std::isfinite(deltaTime) || deltaTime < 0.0f)
        {
            setError("Timer delta time must be a finite, non-negative value.");
            return -1;
        }
        std::lock_guard<std::mutex> lock(gMutex);
        TimerState *entry = findTimer(handle);
        if (entry == nullptr)
        {
            setError("Timer handle is invalid or has been destroyed.");
            return -1;
        }
        entry->elapsed = false;
        entry->timer.update(deltaTime);
        return entry->elapsed ? 1 : 0;
    }

    int32_t MossUnity_TimerStop(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        TimerState *entry = findTimer(handle);
        if (entry == nullptr) { setError("Timer handle is invalid."); return 0; }
        entry->timer.stop();
        return 1;
    }

    int32_t MossUnity_TimerReset(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        TimerState *entry = findTimer(handle);
        if (entry == nullptr) { setError("Timer handle is invalid."); return 0; }
        entry->timer.reset();
        return 1;
    }

    int32_t MossUnity_TimerPause(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        TimerState *entry = findTimer(handle);
        if (entry == nullptr) { setError("Timer handle is invalid."); return 0; }
        entry->timer.pause();
        return 1;
    }

    int32_t MossUnity_TimerResume(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        TimerState *entry = findTimer(handle);
        if (entry == nullptr) { setError("Timer handle is invalid."); return 0; }
        entry->timer.resume();
        return 1;
    }

    int32_t MossUnity_TimerIsRunning(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        TimerState *entry = findTimer(handle);
        return entry != nullptr && entry->timer.isRunning() ? 1 : 0;
    }

    int32_t MossUnity_TimerIsPaused(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        TimerState *entry = findTimer(handle);
        return entry != nullptr && entry->timer.isPaused() ? 1 : 0;
    }

    float MossUnity_TimerGetRemaining(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        TimerState *entry = findTimer(handle);
        if (entry == nullptr) { setError("Timer handle is invalid."); return 0.0f; }
        return entry->timer.getRemaining();
    }

    uint64_t MossUnity_JsonParse(const char *jsonUtf8)
    {
        if (!gInitialized.load(std::memory_order_acquire))
        {
            setError("MossUnity native bridge is not initialized.");
            return 0;
        }
        if (jsonUtf8 == nullptr)
        {
            setError("JSON input cannot be null.");
            return 0;
        }
        try
        {
            std::unique_ptr<SIMDJson> parsed = SIMDJson::parse(jsonUtf8);
            std::lock_guard<std::mutex> lock(gMutex);
            if (!gInitialized.load(std::memory_order_acquire))
            {
                setError("MossUnity native bridge was shut down while JSON was being parsed.");
                return 0;
            }
            const uint64_t handle = nextHandle();
            gDocuments.emplace(handle, std::move(parsed));
            return handle;
        }
        catch (const std::exception &exception)
        {
            setError(exception.what());
            return 0;
        }
    }

    void MossUnity_JsonDestroy(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        gDocuments.erase(handle);
    }

    int32_t MossUnity_JsonGetType(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        SIMDJson *document = findDocument(handle);
        if (document == nullptr) { setError("JSON document handle is invalid."); return -1; }
        return static_cast<int32_t>(document->type());
    }

    int32_t MossUnity_JsonGetDump(uint64_t handle, char *buffer, int32_t capacity)
    {
        try
        {
            std::lock_guard<std::mutex> lock(gMutex);
            SIMDJson *document = findDocument(handle);
            if (document == nullptr) { setError("JSON document handle is invalid."); return -1; }
            return copyUtf8(document->dump(), buffer, capacity);
        }
        catch (const std::exception &exception)
        {
            setError(exception.what());
            return -1;
        }
        catch (...)
        {
            setError("Unknown error while serializing a JSON document.");
            return -1;
        }
    }

    int32_t MossUnity_JsonTryGetNumber(uint64_t handle, const char *keyUtf8, double *outValue)
    {
        if (outValue == nullptr) { setError("Output number pointer cannot be null."); return 0; }
        *outValue = 0.0;
        std::lock_guard<std::mutex> lock(gMutex);
        const SIMDJson *value = findField(handle, keyUtf8);
        if (value == nullptr || value->type() != Type::Number) return 0;
        *outValue = value->as_num();
        return 1;
    }

    int32_t MossUnity_JsonTryGetBoolean(uint64_t handle, const char *keyUtf8, int32_t *outValue)
    {
        if (outValue == nullptr) { setError("Output boolean pointer cannot be null."); return 0; }
        *outValue = 0;
        std::lock_guard<std::mutex> lock(gMutex);
        const SIMDJson *value = findField(handle, keyUtf8);
        if (value == nullptr || value->type() != Type::Bool) return 0;
        *outValue = value->as_bool() ? 1 : 0;
        return 1;
    }

    int32_t MossUnity_JsonGetString(uint64_t handle, const char *keyUtf8, char *buffer, int32_t capacity)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        const SIMDJson *value = findField(handle, keyUtf8);
        if (value == nullptr || value->type() != Type::String) return 0;
        return copyUtf8(value->as_str(), buffer, capacity);
    }

    int32_t MossUnity_JsonGetFieldDump(uint64_t handle, const char *keyUtf8, char *buffer, int32_t capacity)
    {
        try
        {
            std::lock_guard<std::mutex> lock(gMutex);
            const SIMDJson *value = findField(handle, keyUtf8);
            if (value == nullptr) return 0;
            return copyUtf8(dumpValue(value), buffer, capacity);
        }
        catch (const std::exception &exception)
        {
            setError(exception.what());
            return -1;
        }
        catch (...)
        {
            setError("Unknown error while serializing a JSON field.");
            return -1;
        }
    }

    int32_t MossUnity_JsonGetArrayCount(uint64_t handle)
    {
        std::lock_guard<std::mutex> lock(gMutex);
        SIMDJson *document = findDocument(handle);
        if (document == nullptr || document->type() != Type::Array) return -1;
        return static_cast<int32_t>(document->as_arr().size());
    }

    int32_t MossUnity_JsonGetArrayItemDump(uint64_t handle, int32_t index, char *buffer, int32_t capacity)
    {
        try
        {
            std::lock_guard<std::mutex> lock(gMutex);
            SIMDJson *document = findDocument(handle);
            if (document == nullptr || document->type() != Type::Array || index < 0 || static_cast<size_t>(index) >= document->as_arr().size())
                return 0;
            return copyUtf8(dumpValue(document->as_arr()[static_cast<size_t>(index)].get()), buffer, capacity);
        }
        catch (const std::exception &exception)
        {
            setError(exception.what());
            return -1;
        }
        catch (...)
        {
            setError("Unknown error while serializing a JSON array item.");
            return -1;
        }
    }
}
