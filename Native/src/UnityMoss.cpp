#include <UnityMoss/UnityMossAPI.h>

// Use Moss's concrete public physics headers rather than Moss_Physics.h. The latter
// also declares convenience C-style structs named ContactSettings/EPhysicsUpdateError
// that conflict with the native ContactListener/PhysicsSystem declarations.
#include <Moss/Moss_stdinc.h>
#include <Moss/Variants/TArray.h>
#include <Moss/Variants/Quat.h>
#include <Moss/Variants/Vector/Vec3.h>
#include <Moss/Geometry/Triangle.h>
#include <Moss/Core/JobSystemThreadPool.h>
#include <Moss/Core/TempAllocator.h>
#include <Moss/Physics/PhysicsSystem.h>
#include <Moss/Physics/Body/Body.h>
#include <Moss/Physics/Collision/BroadPhase/BroadPhase.h>
#include <Moss/Physics/Collision/ContactListener.h>
#include <Moss/Physics/Collision/NarrowPhaseQuery.h>
#include <Moss/Physics/Collision/RayCast.h>
#include <Moss/Physics/Constraints/Constraints.h>
#include <Moss/Physics/Collision/Shape/Shapes.h>

#include <algorithm>
#include <atomic>
#include <array>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <memory>
#include <mutex>
#include <string>
#include <unordered_map>
#include <vector>

namespace {
thread_local std::string g_lastError;
std::atomic<bool> g_initialized{false};
std::once_flag g_allocatorOnce;
std::atomic<uint64_t> g_nextWorld{1};

void SetError(const char* text) { g_lastError = text ? text : "Unknown UnityMoss error"; }
UM_Result Fail(UM_Result code, const char* message) { SetError(message); return code; }
bool IsFinite(UM_Vec3 v) { return std::isfinite(v.x) && std::isfinite(v.y) && std::isfinite(v.z); }
bool IsFinite(UM_Quat q) { return std::isfinite(q.x) && std::isfinite(q.y) && std::isfinite(q.z) && std::isfinite(q.w); }

// Unity is left-handed. Moss/Jolt is right-handed. Reflect Z at the boundary.
Vec3 ToMoss(UM_Vec3 v) { return Vec3(v.x, v.y, -v.z); }
UM_Vec3 ToUnity(Vec3 v) { return {v.GetX(), v.GetY(), -v.GetZ()}; }
RVec3 ToMossPosition(UM_Vec3 v) { return RVec3(v.x, v.y, -v.z); }
UM_Vec3 ToUnityPosition(RVec3 v) { return {float(v.GetX()), float(v.GetY()), float(-v.GetZ())}; }
Quat ToMoss(UM_Quat q) { return Quat(-q.x, -q.y, q.z, q.w); }
UM_Quat ToUnity(Quat q) { return {-q.GetX(), -q.GetY(), q.GetZ(), q.GetW()}; }

struct PairKey {
    uint64_t a = 0, b = 0;
    bool operator==(const PairKey& r) const noexcept { return a == r.a && b == r.b; }
};
struct PairHash {
    size_t operator()(const PairKey& p) const noexcept {
        const auto h1 = std::hash<uint64_t>{}(p.a);
        const auto h2 = std::hash<uint64_t>{}(p.b);
        return h1 ^ (h2 + 0x9e3779b97f4a7c15ull + (h1 << 6) + (h1 >> 2));
    }
};
struct PairState { uint64_t idA, idB; bool trigger; };

class UnityMossContactListener final : public ContactListener {
public:
    void BeginStep() {
        std::lock_guard<std::mutex> lock(mutex);
        current.clear();
    }
    void OnContactAdded(const Body& a, const Body& b, const ContactManifold&, ContactSettings& settings) override {
        Record(a, b, settings.mIsSensor);
    }
    void OnContactPersisted(const Body& a, const Body& b, const ContactManifold&, ContactSettings& settings) override {
        Record(a, b, settings.mIsSensor);
    }
    std::vector<UM_PhysicsEvent> EndStep() {
        std::lock_guard<std::mutex> lock(mutex);
        std::vector<UM_PhysicsEvent> events;
        for (const auto& [key, state] : current) {
            auto old = previous.find(key);
            const bool trigger = state.trigger;
            UM_PhysicsEvent e{};
            e.type = trigger ? (old == previous.end() ? UM_EVENT_TRIGGER_ENTER : UM_EVENT_TRIGGER_STAY)
                             : (old == previous.end() ? UM_EVENT_COLLISION_ENTER : UM_EVENT_COLLISION_STAY);
            e.bodyA = state.idA; e.bodyB = state.idB;
            e.userDataA = state.idA; e.userDataB = state.idB;
            events.push_back(e);
        }
        for (const auto& [key, state] : previous) {
            if (current.find(key) != current.end()) continue;
            UM_PhysicsEvent e{};
            e.type = state.trigger ? UM_EVENT_TRIGGER_EXIT : UM_EVENT_COLLISION_EXIT;
            e.bodyA = state.idA; e.bodyB = state.idB;
            e.userDataA = state.idA; e.userDataB = state.idB;
            events.push_back(e);
        }
        previous = current;
        return events;
    }
    void Clear() {
        std::lock_guard<std::mutex> lock(mutex);
        current.clear(); previous.clear();
    }
private:
    void Record(const Body& a, const Body& b, bool trigger) {
        uint64_t idA = a.GetUserData();
        uint64_t idB = b.GetUserData();
        if (idA == 0 || idB == 0) return;
        PairKey key{std::min(idA, idB), std::max(idA, idB)};
        std::lock_guard<std::mutex> lock(mutex);
        auto& state = current[key];
        state.idA = key.a; state.idB = key.b; state.trigger = state.trigger || trigger;
    }
    std::mutex mutex;
    std::unordered_map<PairKey, PairState, PairHash> current, previous;
};

struct BodyRecord { BodyID mossID; UM_BodyID externalID; uint64_t userData; };
struct ConstraintRecord { std::unique_ptr<TwoBodyConstraint> constraint; UM_BodyID bodyA = 0; UM_BodyID bodyB = 0; };

// Sixteen object layers are exposed to Unity. The broadphase uses two buckets
// for coarse partitioning; the symmetric object-layer matrix makes final decisions.
class UnityMossBroadPhaseLayerInterface final : public BroadPhaseLayerInterface {
public:
    uint32_t GetNumBroadPhaseLayers() const override { return 2; }
    BroadPhaseLayer GetBroadPhaseLayer(ObjectLayer layer) const override {
        return BroadPhaseLayer(static_cast<BroadPhaseLayer::Type>(layer == 0 ? 0 : 1));
    }
#if defined(MOSS_EXTERNAL_PROFILE) || defined(MOSS_PROFILE_ENABLED)
    const char* GetBroadPhaseLayerName(BroadPhaseLayer layer) const override {
        return layer.GetValue() == 0 ? "UnityMossStatic" : "UnityMossDynamic";
    }
#endif
};

class UnityMossObjectLayerPairFilter final : public ObjectLayerPairFilter {
public:
    UnityMossObjectLayerPairFilter() { for (auto& row : masks) row.store(0xffffu); }
    bool ShouldCollide(ObjectLayer a, ObjectLayer b) const override {
        if (a >= kCollisionLayerCount || b >= kCollisionLayerCount) return false;
        return (masks[a].load(std::memory_order_relaxed) & (uint16_t(1u) << b)) != 0;
    }
    void SetCollision(uint32_t a, uint32_t b, bool enabled) {
        const uint16_t bitB = uint16_t(1u) << b;
        const uint16_t bitA = uint16_t(1u) << a;
        if (enabled) {
            masks[a].fetch_or(bitB, std::memory_order_relaxed);
            masks[b].fetch_or(bitA, std::memory_order_relaxed);
        } else {
            masks[a].fetch_and(uint16_t(~bitB), std::memory_order_relaxed);
            masks[b].fetch_and(uint16_t(~bitA), std::memory_order_relaxed);
        }
    }
private:
    static constexpr uint32_t kCollisionLayerCount = 16;
    std::array<std::atomic<uint16_t>, kCollisionLayerCount> masks;
};

class UnityMossObjectVsBroadPhaseLayerFilter final : public ObjectVsBroadPhaseLayerFilter {
public:
    bool ShouldCollide(ObjectLayer objectLayer, BroadPhaseLayer broadPhaseLayer) const override {
        return objectLayer < 16 && broadPhaseLayer.GetValue() < 2;
    }
};

struct World {
    // Interface objects must outlive PhysicsSystem::Init's references. Declaration order
    // ensures PhysicsSystem is destroyed before these interfaces.
    UnityMossBroadPhaseLayerInterface broadPhaseInterface;
    UnityMossObjectLayerPairFilter objectLayerFilter;
    UnityMossObjectVsBroadPhaseLayerFilter objectVsBroadPhaseFilter;
    JobSystemThreadPool jobs;
    TempAllocatorImplWithMallocFallback tempAllocator;
    PhysicsSystem physics;
    UnityMossContactListener contacts;
    std::unordered_map<UM_BodyID, BodyRecord> bodies;
    std::unordered_map<UM_ConstraintID, ConstraintRecord> constraints;
    std::vector<UM_PhysicsEvent> eventQueue;
    std::mutex eventMutex;
    uint64_t nextBody = 1;
    uint64_t nextConstraint = 1;
    int collisionSteps = 1;

    explicit World(const UM_WorldConfig& c)
        : jobs(2048, 64, c.workerThreads),
          tempAllocator(c.tempAllocatorBytes ? c.tempAllocatorBytes : 16u * 1024u * 1024u),
          collisionSteps(std::max(1, c.collisionSteps)) {
        physics.Init(c.maxBodies ? c.maxBodies : 65536, 0,
                     c.maxBodyPairs ? c.maxBodyPairs : 65536,
                     c.maxContactConstraints ? c.maxContactConstraints : 10240,
                     broadPhaseInterface, objectVsBroadPhaseFilter, objectLayerFilter);
        physics.SetGravity(ToMoss(c.gravity));
        physics.SetContactListener(&contacts);
    }

    ~World() {
        physics.SetContactListener(nullptr);
        for (auto& [_, entry] : constraints) {
            physics.RemoveConstraint(entry.constraint.get());
        }
        constraints.clear();
        auto& bi = physics.GetBodyInterface();
        for (auto& [_, entry] : bodies) {
            if (bi.IsAdded(entry.mossID)) bi.RemoveBody(entry.mossID);
            bi.DestroyBody(entry.mossID);
        }
        bodies.clear();
    }

    BodyID FindBody(UM_BodyID id) const {
        auto it = bodies.find(id);
        return it == bodies.end() ? BodyID() : it->second.mossID;
    }

    UM_Result CreateBodyInternal(const UM_BodyConfig& c, ShapeSettings* shape, UM_BodyID* outBody) {
        if (!shape || !outBody) { delete shape; return Fail(UM_RESULT_INVALID_ARGUMENT, "Invalid body shape or output pointer"); }
        if (c.objectLayer >= 16) { delete shape; return Fail(UM_RESULT_INVALID_ARGUMENT, "UnityMoss supports collision layers 0 through 15"); }
        if (c.motionType < UM_MOTION_STATIC || c.motionType > UM_MOTION_DYNAMIC) { delete shape;
            return Fail(UM_RESULT_INVALID_ARGUMENT, "Invalid motion type"); }
        if (c.shapeType == UM_SHAPE_MESH && c.motionType != UM_MOTION_STATIC) { delete shape;
            return Fail(UM_RESULT_UNSUPPORTED, "Moss MeshShape is static-only; use a convex collider for dynamic bodies"); }

        const EMotionType motion = c.motionType == UM_MOTION_STATIC ? EMotionType::Static :
            (c.motionType == UM_MOTION_KINEMATIC ? EMotionType::Kinematic : EMotionType::Dynamic);
        const UM_BodyID external = nextBody++;
        BodyCreationSettings settings(shape, ToMossPosition(c.position), ToMoss(c.rotation), motion, ObjectLayer(c.objectLayer));
        settings.mUserData = external;
        settings.mFriction = std::max(0.0f, c.friction);
        settings.mRestitution = std::max(0.0f, c.restitution);
        settings.mLinearDamping = std::max(0.0f, c.linearDamping);
        settings.mAngularDamping = std::max(0.0f, c.angularDamping);
        settings.mGravityFactor = c.gravityFactor;
        settings.mIsSensor = c.isTrigger != 0;
        settings.mAllowSleeping = c.allowSleeping != 0;
        settings.mAllowDynamicOrKinematic = true;
        if (motion == EMotionType::Dynamic && c.mass > 0.0f) {
            settings.mOverrideMassProperties = EOverrideMassProperties::CalculateInertia;
            settings.mMassPropertiesOverride.mMass = c.mass;
        }
        BodyID body = physics.GetBodyInterface().CreateAndAddBody(settings,
            motion == EMotionType::Static ? EActivation::DontActivate : EActivation::Activate);
        if (body.IsInvalid()) return Fail(UM_RESULT_OUT_OF_MEMORY, "Moss Physics could not allocate a body ID");
        bodies.emplace(external, BodyRecord{body, external, c.userData});
        *outBody = external;
        return UM_RESULT_OK;
    }

    void AppendEvents(std::vector<UM_PhysicsEvent>&& events) {
        for (auto& event : events) {
            auto a = bodies.find(event.bodyA);
            auto b = bodies.find(event.bodyB);
            event.userDataA = a == bodies.end() ? 0 : a->second.userData;
            event.userDataB = b == bodies.end() ? 0 : b->second.userData;
        }
        std::lock_guard<std::mutex> lock(eventMutex);
        eventQueue.insert(eventQueue.end(), events.begin(), events.end());
    }
};

std::mutex g_worldMutex;
std::unordered_map<UM_WorldID, std::unique_ptr<World>> g_worlds;
World* GetWorld(UM_WorldID id) {
    std::lock_guard<std::mutex> lock(g_worldMutex);
    auto it = g_worlds.find(id);
    return it == g_worlds.end() ? nullptr : it->second.get();
}
UM_Result GetBody(World* w, UM_BodyID id, BodyID& out) {
    if (!w) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    out = w->FindBody(id);
    if (out.IsInvalid()) return Fail(UM_RESULT_NOT_FOUND, "Physics body does not exist");
    return UM_RESULT_OK;
}
}

extern "C" {
uint32_t UM_CALL UM_GetABIVersion(void) { return UM_ABI_VERSION; }
const char* UM_CALL UM_GetLastError(void) { return g_lastError.c_str(); }
UM_Result UM_CALL UM_Initialize(void) {
    try {
        // Moss's custom allocator hooks are process-global and must be installed
        // before the first Moss physics allocation. Several Unity worlds may ask
        // for initialisation, so guard registration with call_once.
        std::call_once(g_allocatorOnce, [] { RegisterDefaultAllocator(); });
        g_initialized.store(true);
        g_lastError.clear();
        return UM_RESULT_OK;
    } catch (...) {
        return Fail(UM_RESULT_INTERNAL_ERROR, "Moss allocator initialisation failed");
    }
}
void UM_CALL UM_Shutdown(void) {
    std::lock_guard<std::mutex> lock(g_worldMutex);
    g_worlds.clear();
    g_initialized.store(false);
}
UM_Result UM_CALL UM_CreateWorld(const UM_WorldConfig* config, UM_WorldID* outWorld) {
    if (!config || !outWorld) return Fail(UM_RESULT_INVALID_ARGUMENT, "UM_CreateWorld requires config and output pointer");
    if (!IsFinite(config->gravity) || config->workerThreads < -1 || config->collisionSteps < 1)
        return Fail(UM_RESULT_INVALID_ARGUMENT, "World gravity, worker count or collision step count is invalid");
    if (!g_initialized.load()) UM_Initialize();
    try {
        auto world = std::make_unique<World>(*config);
        const UM_WorldID id = g_nextWorld.fetch_add(1);
        std::lock_guard<std::mutex> lock(g_worldMutex);
        g_worlds.emplace(id, std::move(world));
        *outWorld = id;
        return UM_RESULT_OK;
    } catch (const std::bad_alloc&) { return Fail(UM_RESULT_OUT_OF_MEMORY, "Unable to allocate UnityMoss world"); }
      catch (...) { return Fail(UM_RESULT_INTERNAL_ERROR, "Failed to initialise Moss Physics world"); }
}
UM_Result UM_CALL UM_DestroyWorld(UM_WorldID id) {
    std::lock_guard<std::mutex> lock(g_worldMutex);
    if (g_worlds.erase(id) == 0) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    return UM_RESULT_OK;
}
UM_Result UM_CALL UM_WorldSetGravity(UM_WorldID id, UM_Vec3 gravity) {
    auto* w = GetWorld(id); if (!w) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    if (!IsFinite(gravity)) return Fail(UM_RESULT_INVALID_ARGUMENT, "Gravity must contain finite values");
    w->physics.SetGravity(ToMoss(gravity)); return UM_RESULT_OK;
}
UM_Result UM_CALL UM_WorldStep(UM_WorldID id, float dt) {
    auto* w = GetWorld(id); if (!w) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    if (!(dt >= 0.0f) || !std::isfinite(dt)) return Fail(UM_RESULT_INVALID_ARGUMENT, "deltaTime must be finite and non-negative");
    if (dt == 0.0f) return UM_RESULT_OK;
    w->contacts.BeginStep();
    const auto result = w->physics.Update(dt, w->collisionSteps, &w->tempAllocator, &w->jobs);
    w->AppendEvents(w->contacts.EndStep());
    return static_cast<int>(result) == 0 ? UM_RESULT_OK : Fail(UM_RESULT_INTERNAL_ERROR, "Moss Physics reported a simulation update error");
}
uint32_t UM_CALL UM_WorldGetBodyCount(UM_WorldID id) { auto* w = GetWorld(id); return w ? w->physics.GetNumBodies() : 0; }
uint32_t UM_CALL UM_WorldGetActiveBodyCount(UM_WorldID id) { auto* w = GetWorld(id); return w ? w->physics.GetNumActiveBodies(EBodyType::RigidBody) : 0; }
UM_Result UM_CALL UM_WorldSetLayerCollision(UM_WorldID id, uint32_t layerA, uint32_t layerB, uint8_t enabled) {
    auto* w = GetWorld(id);
    if (!w) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    if (layerA >= 16 || layerB >= 16) return Fail(UM_RESULT_INVALID_ARGUMENT, "Collision layers must be in the range 0 through 15");
    w->objectLayerFilter.SetCollision(layerA, layerB, enabled != 0);
    return UM_RESULT_OK;
}

UM_Result UM_CALL UM_BodyCreate(UM_WorldID id, const UM_BodyConfig* c, UM_BodyID* out) {
    auto* w = GetWorld(id); if (!w) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    if (!c || !out) return Fail(UM_RESULT_INVALID_ARGUMENT, "Invalid body config/output pointer");
    if (!IsFinite(c->position) || !IsFinite(c->rotation) || !IsFinite(c->size) ||
        !std::isfinite(c->mass) || !std::isfinite(c->friction) || !std::isfinite(c->restitution) ||
        !std::isfinite(c->linearDamping) || !std::isfinite(c->angularDamping) || !std::isfinite(c->gravityFactor))
        return Fail(UM_RESULT_INVALID_ARGUMENT, "Body settings must contain finite values");
    ShapeSettings* shape = nullptr;
    switch (c->shapeType) {
        case UM_SHAPE_BOX: shape = new BoxShapeSettings(Vec3(std::max(0.001f, c->size.x * .5f), std::max(0.001f, c->size.y * .5f), std::max(0.001f, c->size.z * .5f))); break;
        case UM_SHAPE_SPHERE: shape = new SphereShapeSettings(std::max(0.001f, c->size.x)); break;
        case UM_SHAPE_CAPSULE: shape = new CapsuleShapeSettings(std::max(0.0f, c->size.y * .5f), std::max(0.001f, c->size.x)); break;
        default: return Fail(UM_RESULT_UNSUPPORTED, "Use UM_BodyCreateMesh for mesh colliders");
    }
    return w->CreateBodyInternal(*c, shape, out);
}
UM_Result UM_CALL UM_BodyCreateMesh(UM_WorldID id, const UM_BodyConfig* c, const float* vertices, uint32_t vertexCount, const uint32_t* indices, uint32_t indexCount, UM_BodyID* out) {
    auto* w = GetWorld(id); if (!w) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    if (!c || !out || !vertices || !indices || vertexCount < 3 || indexCount < 3 || indexCount % 3 != 0)
        return Fail(UM_RESULT_INVALID_ARGUMENT, "Mesh collider requires at least 3 vertices and a triangle index list");
    if (!IsFinite(c->position) || !IsFinite(c->rotation) || !IsFinite(c->size) ||
        !std::isfinite(c->mass) || !std::isfinite(c->friction) || !std::isfinite(c->restitution) ||
        !std::isfinite(c->linearDamping) || !std::isfinite(c->angularDamping) || !std::isfinite(c->gravityFactor))
        return Fail(UM_RESULT_INVALID_ARGUMENT, "Mesh body settings must contain finite values");
    for (uint32_t i = 0; i < vertexCount * 3u; ++i)
        if (!std::isfinite(vertices[i])) return Fail(UM_RESULT_INVALID_ARGUMENT, "Mesh vertices must contain finite values");
    if (c->shapeType != UM_SHAPE_MESH) return Fail(UM_RESULT_INVALID_ARGUMENT, "Mesh creation requires UM_SHAPE_MESH");
    if (c->motionType != UM_MOTION_STATIC) return Fail(UM_RESULT_UNSUPPORTED, "Moss MeshShape is static-only");
    TriangleList triangles;
    triangles.reserve(indexCount / 3);
    for (uint32_t i = 0; i < indexCount; i += 3) {
        const uint32_t ia = indices[i], ib = indices[i + 1], ic = indices[i + 2];
        if (ia >= vertexCount || ib >= vertexCount || ic >= vertexCount)
            return Fail(UM_RESULT_INVALID_ARGUMENT, "Mesh index is outside vertex array");
        auto v = [vertices](uint32_t n) { return Vec3(vertices[n * 3], vertices[n * 3 + 1], -vertices[n * 3 + 2]); };
        // Reflecting Z changes handedness; swap the second and third vertex to preserve face orientation.
        triangles.push_back(Triangle(v(ia), v(ic), v(ib)));
    }
    auto* shape = new MeshShapeSettings(triangles);
    return w->CreateBodyInternal(*c, shape, out);
}
UM_Result UM_CALL UM_BodyDestroy(UM_WorldID id, UM_BodyID external) {
    auto* w = GetWorld(id); if (!w) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    auto it = w->bodies.find(external); if (it == w->bodies.end()) return Fail(UM_RESULT_NOT_FOUND, "Physics body does not exist");
    auto& bi = w->physics.GetBodyInterface();
    for (auto c = w->constraints.begin(); c != w->constraints.end();) {
        if (c->second.bodyA == external || c->second.bodyB == external) {
            w->physics.RemoveConstraint(c->second.constraint.get());
            c = w->constraints.erase(c);
        } else ++c;
    }
    if (bi.IsAdded(it->second.mossID)) bi.RemoveBody(it->second.mossID);
    bi.DestroyBody(it->second.mossID);
    w->bodies.erase(it);
    return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodyGetTransform(UM_WorldID id, UM_BodyID external, UM_Transform* out) {
    auto* w = GetWorld(id); if (!out) return Fail(UM_RESULT_INVALID_ARGUMENT, "Transform output pointer is null");
    BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    RVec3 p; Quat q; w->physics.GetBodyInterface().GetPositionAndRotation(body, p, q);
    out->position = ToUnityPosition(p); out->rotation = ToUnity(q); return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodySetTransform(UM_WorldID id, UM_BodyID external, UM_Transform t, uint8_t activate) {
    auto* w = GetWorld(id); BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    if (!IsFinite(t.position) || !IsFinite(t.rotation)) return Fail(UM_RESULT_INVALID_ARGUMENT, "Transform must contain finite values");
    w->physics.GetBodyInterface().SetPositionAndRotation(body, ToMossPosition(t.position), ToMoss(t.rotation), activate ? EActivation::Activate : EActivation::DontActivate);
    return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodySetMotionType(UM_WorldID id, UM_BodyID external, UM_MotionType type) {
    auto* w = GetWorld(id); BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    if (type < UM_MOTION_STATIC || type > UM_MOTION_DYNAMIC) return Fail(UM_RESULT_INVALID_ARGUMENT, "Invalid motion type");
    const EMotionType motion = type == UM_MOTION_STATIC ? EMotionType::Static :
        (type == UM_MOTION_KINEMATIC ? EMotionType::Kinematic : EMotionType::Dynamic);
    w->physics.GetBodyInterface().SetMotionType(body, motion, motion == EMotionType::Static ? EActivation::DontActivate : EActivation::Activate);
    return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodyMoveKinematic(UM_WorldID id, UM_BodyID external, UM_Transform t, float dt) {
    auto* w = GetWorld(id); BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    if (!IsFinite(t.position) || !IsFinite(t.rotation) || !std::isfinite(dt) || dt < 0.0f)
        return Fail(UM_RESULT_INVALID_ARGUMENT, "Kinematic target and deltaTime must be finite and non-negative");
    w->physics.GetBodyInterface().MoveKinematic(body, ToMossPosition(t.position), ToMoss(t.rotation), dt); return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodySetLinearVelocity(UM_WorldID id, UM_BodyID external, UM_Vec3 v) {
    auto* w = GetWorld(id); BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    if (!IsFinite(v)) return Fail(UM_RESULT_INVALID_ARGUMENT, "Velocity must contain finite values");
    w->physics.GetBodyInterface().SetLinearVelocity(body, ToMoss(v)); return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodyGetLinearVelocity(UM_WorldID id, UM_BodyID external, UM_Vec3* out) {
    auto* w = GetWorld(id); if (!out) return Fail(UM_RESULT_INVALID_ARGUMENT, "Velocity output pointer is null");
    BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    *out = ToUnity(w->physics.GetBodyInterface().GetLinearVelocity(body)); return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodyAddForce(UM_WorldID id, UM_BodyID external, UM_Vec3 f) {
    auto* w = GetWorld(id); BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    if (!IsFinite(f)) return Fail(UM_RESULT_INVALID_ARGUMENT, "Force must contain finite values");
    w->physics.GetBodyInterface().AddForce(body, ToMoss(f)); return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodyAddImpulse(UM_WorldID id, UM_BodyID external, UM_Vec3 f) {
    auto* w = GetWorld(id); BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    if (!IsFinite(f)) return Fail(UM_RESULT_INVALID_ARGUMENT, "Impulse must contain finite values");
    w->physics.GetBodyInterface().AddImpulse(body, ToMoss(f)); return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodySetFriction(UM_WorldID id, UM_BodyID external, float f) {
    auto* w = GetWorld(id); BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    if (!std::isfinite(f) || f < 0.0f) return Fail(UM_RESULT_INVALID_ARGUMENT, "Friction must be finite and non-negative");
    w->physics.GetBodyInterface().SetFriction(body, f); return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodySetRestitution(UM_WorldID id, UM_BodyID external, float f) {
    auto* w = GetWorld(id); BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    if (!std::isfinite(f) || f < 0.0f) return Fail(UM_RESULT_INVALID_ARGUMENT, "Restitution must be finite and non-negative");
    w->physics.GetBodyInterface().SetRestitution(body, f); return UM_RESULT_OK;
}
UM_Result UM_CALL UM_BodySetGravityFactor(UM_WorldID id, UM_BodyID external, float f) {
    auto* w = GetWorld(id); BodyID body; auto result = GetBody(w, external, body); if (result != UM_RESULT_OK) return result;
    if (!std::isfinite(f)) return Fail(UM_RESULT_INVALID_ARGUMENT, "Gravity factor must be finite");
    w->physics.GetBodyInterface().SetGravityFactor(body, f); return UM_RESULT_OK;
}

UM_Result UM_CALL UM_Raycast(UM_WorldID id, UM_Vec3 origin, UM_Vec3 direction, float distance, UM_RaycastHit* out) {
    auto* w = GetWorld(id); if (!w) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    if (!out || distance < 0.0f || !std::isfinite(distance) || !std::isfinite(origin.x) || !std::isfinite(origin.y) || !std::isfinite(origin.z) || !std::isfinite(direction.x) || !std::isfinite(direction.y) || !std::isfinite(direction.z)) return Fail(UM_RESULT_INVALID_ARGUMENT, "Invalid raycast parameters");
    std::memset(out, 0, sizeof(*out));
    Vec3 dir = ToMoss(direction);
    const float length = dir.Length(); if (length <= 1.0e-6f) return Fail(UM_RESULT_INVALID_ARGUMENT, "Ray direction must not be zero");
    dir *= distance / length;
    RRayCast ray(ToMossPosition(origin), dir);
    RayCastResult hit;
    if (!w->physics.GetNarrowPhaseQuery().CastRay(ray, hit)) return UM_RESULT_OK;
    out->hit = 1; out->fraction = hit.mFraction; out->distance = hit.mFraction * distance;
    out->body = 0;
    for (const auto& [external, record] : w->bodies) if (record.mossID == hit.mBodyID) { out->body = external; out->userData = record.userData; break; }
    const RVec3 point = ray.GetPointOnRay(hit.mFraction); out->point = ToUnityPosition(point);
    BodyLockRead lock(w->physics.GetBodyLockInterface(), hit.mBodyID);
    if (lock.Succeeded()) out->normal = ToUnity(lock.GetBody().GetWorldSpaceSurfaceNormal(hit.mSubShapeID2, point));
    return UM_RESULT_OK;
}
uint32_t UM_CALL UM_PollEvents(UM_WorldID id, UM_PhysicsEvent* events, uint32_t capacity) {
    auto* w = GetWorld(id); if (!w || !events || capacity == 0) return 0;
    std::lock_guard<std::mutex> lock(w->eventMutex);
    const uint32_t count = static_cast<uint32_t>(std::min<size_t>(capacity, w->eventQueue.size()));
    for (uint32_t i = 0; i < count; ++i) events[i] = w->eventQueue[i];
    w->eventQueue.erase(w->eventQueue.begin(), w->eventQueue.begin() + count);
    return count;
}

UM_Result UM_CALL UM_ConstraintCreate(UM_WorldID id, UM_BodyID bodyA, UM_BodyID bodyB, UM_ConstraintType type,
    UM_Vec3 anchorA, UM_Vec3 anchorB, UM_Vec3 axis, float minDist, float maxDist, UM_ConstraintID* out) {
    auto* w = GetWorld(id); if (!w || !out) return Fail(UM_RESULT_INVALID_ARGUMENT, "Invalid world or constraint output pointer");
    BodyID a = w->FindBody(bodyA), b = w->FindBody(bodyB);
    if (a.IsInvalid() || b.IsInvalid()) return Fail(UM_RESULT_NOT_FOUND, "Constraint body was not found");
    if (!IsFinite(anchorA) || !IsFinite(anchorB) || !IsFinite(axis) ||
        !std::isfinite(minDist) || !std::isfinite(maxDist) ||
        (type == UM_CONSTRAINT_DISTANCE && (minDist < 0.0f || maxDist < minDist)))
        return Fail(UM_RESULT_INVALID_ARGUMENT, "Constraint anchors, axis and distances are invalid");
    TwoBodyConstraintSettings* settings = nullptr;
    switch (type) {
        case UM_CONSTRAINT_FIXED: { auto* s = new FixedConstraintSettings(); s->mAutoDetectPoint = true; settings = s; break; }
        case UM_CONSTRAINT_HINGE: { auto* s = new HingeConstraintSettings(); s->mPoint1 = ToMossPosition(anchorA); s->mPoint2 = ToMossPosition(anchorB); s->mHingeAxis1 = ToMoss(axis); s->mHingeAxis2 = ToMoss(axis); settings = s; break; }
        case UM_CONSTRAINT_DISTANCE: { auto* s = new DistanceConstraintSettings(); s->mPoint1 = ToMossPosition(anchorA); s->mPoint2 = ToMossPosition(anchorB); s->mMinDistance = minDist; s->mMaxDistance = maxDist; settings = s; break; }
        case UM_CONSTRAINT_POINT: { auto* s = new PointConstraintSettings(); s->mPoint1 = ToMossPosition(anchorA); s->mPoint2 = ToMossPosition(anchorB); settings = s; break; }
        default: return Fail(UM_RESULT_UNSUPPORTED, "Unknown constraint type");
    }
    TwoBodyConstraint* constraint = w->physics.GetBodyInterface().CreateConstraint(settings, a, b);
    delete settings;
    if (!constraint) return Fail(UM_RESULT_INTERNAL_ERROR, "Moss failed to create constraint");
    w->physics.AddConstraint(constraint);
    const UM_ConstraintID constraintID = w->nextConstraint++;
    w->constraints.emplace(constraintID, ConstraintRecord{std::unique_ptr<TwoBodyConstraint>(constraint), bodyA, bodyB});
    *out = constraintID; return UM_RESULT_OK;
}
UM_Result UM_CALL UM_ConstraintDestroy(UM_WorldID id, UM_ConstraintID constraint) {
    auto* w = GetWorld(id); if (!w) return Fail(UM_RESULT_NOT_FOUND, "Physics world does not exist");
    auto it = w->constraints.find(constraint); if (it == w->constraints.end()) return Fail(UM_RESULT_NOT_FOUND, "Constraint does not exist");
    w->physics.RemoveConstraint(it->second.constraint.get()); w->constraints.erase(it); return UM_RESULT_OK;
}
}
