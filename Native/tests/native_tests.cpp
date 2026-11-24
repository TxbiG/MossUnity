#include "MossUnityNative.h"

#include <stdexcept>
#include <cmath>
#include <cstring>
#include <iostream>
#include <string>

static void require(bool condition, const char *message)
{
    if (!condition) throw std::runtime_error(message);
}

static std::string readVersion()
{
    const int required = MossUnity_GetVersion(nullptr, 0);
    require(required > 1, "version size query failed");
    std::string result(static_cast<size_t>(required), '\0');
    const int written = MossUnity_GetVersion(&result[0], required);
    require(written == required, "version copy failed");
    result.resize(static_cast<size_t>(written - 1));
    return result;
}

static std::string readJson(uint64_t handle)
{
    const int required = MossUnity_JsonGetDump(handle, nullptr, 0);
    require(required > 0, "JSON dump size query failed");
    std::string result(static_cast<size_t>(required), '\0');
    const int written = MossUnity_JsonGetDump(handle, &result[0], required);
    require(written == required, "JSON dump copy failed");
    result.resize(static_cast<size_t>(written - 1));
    return result;
}

int main()
{
    require(MossUnity_GetAbiVersion() == MOSSUNITY_NATIVE_ABI_VERSION, "ABI version mismatch");
    require(readVersion() == "0.2.1", "bridge version mismatch");
    require(MossUnity_Initialize() == 1, "bridge initialization failed");

    const uint64_t features = MossUnity_GetFeatureMask();
    require((features & MOSSUNITY_FEATURE_CORE) != 0, "core feature missing");
    require((features & MOSSUNITY_FEATURE_TIMER) != 0, "timer feature missing");
    require((features & MOSSUNITY_FEATURE_JSON) != 0, "JSON feature missing");

    require(MossUnity_TimerCreate(-1.0f, 0) == 0, "negative timer duration was accepted");

    const uint64_t timer = MossUnity_TimerCreate(1.0f, 0);
    require(timer != 0, "timer creation failed");
    require(MossUnity_TimerUpdate(timer, 0.25f) == 0, "timer elapsed too early");
    require(std::fabs(MossUnity_TimerGetRemaining(timer) - 0.75f) < 0.0001f, "timer remaining time incorrect");
    require(MossUnity_TimerPause(timer) == 1, "timer pause failed");
    require(MossUnity_TimerUpdate(timer, 0.5f) == 0, "paused timer elapsed");
    require(std::fabs(MossUnity_TimerGetRemaining(timer) - 0.75f) < 0.0001f, "paused timer changed remaining time");
    require(MossUnity_TimerResume(timer) == 1, "timer resume failed");
    require(MossUnity_TimerUpdate(timer, 0.75f) == 1, "timer did not report elapsed");
    require(MossUnity_TimerIsRunning(timer) == 0, "one-shot timer remained running");
    require(MossUnity_TimerUpdate(timer, -0.1f) == -1, "negative timer delta was not rejected");
    MossUnity_TimerDestroy(timer);
    require(MossUnity_TimerUpdate(timer, 0.1f) == -1, "destroyed timer handle was accepted");

    const uint64_t repeatingTimer = MossUnity_TimerCreate(0.25f, 1);
    require(repeatingTimer != 0, "repeating timer creation failed");
    require(MossUnity_TimerUpdate(repeatingTimer, 0.25f) == 1, "repeating timer did not report its first expiry");
    require(MossUnity_TimerIsRunning(repeatingTimer) == 1, "repeating timer stopped after expiry");
    require(std::fabs(MossUnity_TimerGetRemaining(repeatingTimer) - 0.25f) < 0.0001f, "repeating timer did not reset its duration");
    MossUnity_TimerDestroy(repeatingTimer);

    const uint64_t document = MossUnity_JsonParse("{\"answer\":42,\"ready\":true,\"name\":\"Moss\",\"items\":[1,2]}");
    require(document != 0, "JSON parse failed");
    require(MossUnity_JsonGetType(document) == 5, "JSON root should be an object");
    double number = 0.0;
    require(MossUnity_JsonTryGetNumber(document, "answer", &number) == 1 && number == 42.0, "JSON number lookup failed");
    int32_t boolean = 0;
    require(MossUnity_JsonTryGetBoolean(document, "ready", &boolean) == 1 && boolean == 1, "JSON boolean lookup failed");
    const uint64_t array = MossUnity_JsonParse("[1,2]");
    require(array != 0 && MossUnity_JsonGetArrayCount(array) == 2, "JSON array count failed");
    require(readJson(document).find("\"answer\":42") != std::string::npos, "JSON dump failed");
    char textBuffer[32] = {};
    const int textRequired = MossUnity_JsonGetString(document, "name", nullptr, 0);
    require(textRequired == 5, "JSON string size query failed");
    const int tooSmall = MossUnity_JsonGetString(document, "name", textBuffer, 2);
    require(tooSmall == -textRequired, "JSON string buffer sizing contract failed");
    const int textBytes = MossUnity_JsonGetString(document, "name", textBuffer, sizeof(textBuffer));
    require(textBytes > 1 && std::strcmp(textBuffer, "Moss") == 0, "JSON string lookup failed");
    char itemBuffer[8] = {};
    const int itemBytes = MossUnity_JsonGetArrayItemDump(array, 1, itemBuffer, sizeof(itemBuffer));
    require(itemBytes > 1 && std::strcmp(itemBuffer, "2") == 0, "JSON array item lookup failed");
    MossUnity_JsonDestroy(document);
    MossUnity_JsonDestroy(array);

    require(MossUnity_JsonParse("{bad json}") == 0, "invalid JSON unexpectedly parsed");
    char errorBuffer[256] = {};
    require(MossUnity_GetLastError(errorBuffer, sizeof(errorBuffer)) > 1, "native error message was not recorded");

    MossUnity_Shutdown();
    std::cout << "MossUnity native tests passed.\n";
    return 0;
}
