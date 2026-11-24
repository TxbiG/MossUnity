#pragma once
#include <stdint.h>

#if defined(_WIN32) && !defined(UNITYMOSS_STATIC)
  #if defined(UNITYMOSS_EXPORTS)
    #define UM_API __declspec(dllexport)
  #else
    #define UM_API __declspec(dllimport)
  #endif
  #define UM_CALL __cdecl
#else
  #if defined(__GNUC__) || defined(__clang__)
    #define UM_API __attribute__((visibility("default")))
  #else
    #define UM_API
  #endif
  #define UM_CALL
#endif

#ifdef __cplusplus
extern "C" {
#endif

#define UM_ABI_VERSION 0x00050000u

typedef uint64_t UM_WorldID;
typedef uint64_t UM_BodyID;
typedef uint64_t UM_ConstraintID;

typedef enum UM_Result {
    UM_RESULT_OK = 0,
    UM_RESULT_INVALID_ARGUMENT = 1,
    UM_RESULT_NOT_FOUND = 2,
    UM_RESULT_OUT_OF_MEMORY = 3,
    UM_RESULT_UNSUPPORTED = 4,
    UM_RESULT_INTERNAL_ERROR = 5
} UM_Result;

typedef enum UM_ShapeType {
    UM_SHAPE_BOX = 0,
    UM_SHAPE_SPHERE = 1,
    UM_SHAPE_CAPSULE = 2,
    UM_SHAPE_MESH = 3
} UM_ShapeType;

typedef enum UM_MotionType {
    UM_MOTION_STATIC = 0,
    UM_MOTION_KINEMATIC = 1,
    UM_MOTION_DYNAMIC = 2
} UM_MotionType;

typedef enum UM_ConstraintType {
    UM_CONSTRAINT_FIXED = 0,
    UM_CONSTRAINT_HINGE = 1,
    UM_CONSTRAINT_DISTANCE = 2,
    UM_CONSTRAINT_POINT = 3
} UM_ConstraintType;

typedef enum UM_EventType {
    UM_EVENT_COLLISION_ENTER = 0,
    UM_EVENT_COLLISION_STAY = 1,
    UM_EVENT_COLLISION_EXIT = 2,
    UM_EVENT_TRIGGER_ENTER = 3,
    UM_EVENT_TRIGGER_STAY = 4,
    UM_EVENT_TRIGGER_EXIT = 5
} UM_EventType;

typedef struct UM_Vec3 { float x, y, z; } UM_Vec3;
typedef struct UM_Quat { float x, y, z, w; } UM_Quat;

typedef struct UM_WorldConfig {
    UM_Vec3 gravity;
    uint32_t maxBodies;
    uint32_t maxBodyPairs;
    uint32_t maxContactConstraints;
    uint32_t tempAllocatorBytes;
    int32_t workerThreads; /* -1 = Moss thread-pool default */
    int32_t collisionSteps;
} UM_WorldConfig;

typedef struct UM_BodyConfig {
    UM_ShapeType shapeType;
    UM_MotionType motionType;
    UM_Vec3 position;
    UM_Quat rotation;
    UM_Vec3 size;      /* Box full extents; sphere x=radius; capsule x=radius, y=full cylinder height */
    float mass;
    float friction;
    float restitution;
    float linearDamping;
    float angularDamping;
    float gravityFactor;
    uint32_t objectLayer;
    uint8_t isTrigger;
    uint8_t allowSleeping;
    uint8_t reserved[2];
    uint64_t userData;
} UM_BodyConfig;

typedef struct UM_Transform {
    UM_Vec3 position;
    UM_Quat rotation;
} UM_Transform;

typedef struct UM_RaycastHit {
    uint8_t hit;
    uint8_t reserved[7];
    UM_BodyID body;
    uint64_t userData;
    float distance;
    float fraction;
    UM_Vec3 point;
    UM_Vec3 normal;
} UM_RaycastHit;

typedef struct UM_PhysicsEvent {
    UM_EventType type;
    uint32_t reserved;
    UM_BodyID bodyA;
    UM_BodyID bodyB;
    uint64_t userDataA;
    uint64_t userDataB;
} UM_PhysicsEvent;

UM_API uint32_t UM_CALL UM_GetABIVersion(void);
UM_API const char* UM_CALL UM_GetLastError(void);
UM_API UM_Result UM_CALL UM_Initialize(void);
UM_API void UM_CALL UM_Shutdown(void);

UM_API UM_Result UM_CALL UM_CreateWorld(const UM_WorldConfig* config, UM_WorldID* outWorld);
UM_API UM_Result UM_CALL UM_DestroyWorld(UM_WorldID world);
UM_API UM_Result UM_CALL UM_WorldSetGravity(UM_WorldID world, UM_Vec3 gravity);
UM_API UM_Result UM_CALL UM_WorldStep(UM_WorldID world, float deltaTime);
UM_API uint32_t UM_CALL UM_WorldGetBodyCount(UM_WorldID world);
UM_API uint32_t UM_CALL UM_WorldGetActiveBodyCount(UM_WorldID world);
UM_API UM_Result UM_CALL UM_WorldSetLayerCollision(UM_WorldID world, uint32_t layerA, uint32_t layerB, uint8_t enabled);

UM_API UM_Result UM_CALL UM_BodyCreate(UM_WorldID world, const UM_BodyConfig* config, UM_BodyID* outBody);
UM_API UM_Result UM_CALL UM_BodyCreateMesh(UM_WorldID world, const UM_BodyConfig* config,
    const float* verticesXYZ, uint32_t vertexCount, const uint32_t* indices, uint32_t indexCount, UM_BodyID* outBody);
UM_API UM_Result UM_CALL UM_BodyDestroy(UM_WorldID world, UM_BodyID body);
UM_API UM_Result UM_CALL UM_BodyGetTransform(UM_WorldID world, UM_BodyID body, UM_Transform* outTransform);
UM_API UM_Result UM_CALL UM_BodySetTransform(UM_WorldID world, UM_BodyID body, UM_Transform transform, uint8_t activate);
UM_API UM_Result UM_CALL UM_BodySetMotionType(UM_WorldID world, UM_BodyID body, UM_MotionType motionType);
UM_API UM_Result UM_CALL UM_BodyMoveKinematic(UM_WorldID world, UM_BodyID body, UM_Transform target, float deltaTime);
UM_API UM_Result UM_CALL UM_BodySetLinearVelocity(UM_WorldID world, UM_BodyID body, UM_Vec3 velocity);
UM_API UM_Result UM_CALL UM_BodyGetLinearVelocity(UM_WorldID world, UM_BodyID body, UM_Vec3* outVelocity);
UM_API UM_Result UM_CALL UM_BodyAddForce(UM_WorldID world, UM_BodyID body, UM_Vec3 force);
UM_API UM_Result UM_CALL UM_BodyAddImpulse(UM_WorldID world, UM_BodyID body, UM_Vec3 impulse);
UM_API UM_Result UM_CALL UM_BodySetFriction(UM_WorldID world, UM_BodyID body, float friction);
UM_API UM_Result UM_CALL UM_BodySetRestitution(UM_WorldID world, UM_BodyID body, float restitution);
UM_API UM_Result UM_CALL UM_BodySetGravityFactor(UM_WorldID world, UM_BodyID body, float factor);

UM_API UM_Result UM_CALL UM_Raycast(UM_WorldID world, UM_Vec3 origin, UM_Vec3 direction, float maxDistance, UM_RaycastHit* outHit);
UM_API uint32_t UM_CALL UM_PollEvents(UM_WorldID world, UM_PhysicsEvent* events, uint32_t capacity);

UM_API UM_Result UM_CALL UM_ConstraintCreate(UM_WorldID world, UM_BodyID bodyA, UM_BodyID bodyB,
    UM_ConstraintType type, UM_Vec3 anchorA, UM_Vec3 anchorB, UM_Vec3 axis, float minDistance, float maxDistance,
    UM_ConstraintID* outConstraint);
UM_API UM_Result UM_CALL UM_ConstraintDestroy(UM_WorldID world, UM_ConstraintID constraint);

#ifdef __cplusplus
}

static_assert(sizeof(UM_Vec3) == 12, "UM_Vec3 ABI layout changed");
static_assert(sizeof(UM_Quat) == 16, "UM_Quat ABI layout changed");
static_assert(sizeof(UM_WorldConfig) == 36, "UM_WorldConfig ABI layout changed");
static_assert(sizeof(UM_BodyConfig) == 88, "UM_BodyConfig ABI layout changed");
static_assert(sizeof(UM_Transform) == 28, "UM_Transform ABI layout changed");
static_assert(sizeof(UM_RaycastHit) == 56, "UM_RaycastHit ABI layout changed");
static_assert(sizeof(UM_PhysicsEvent) == 40, "UM_PhysicsEvent ABI layout changed");
#endif
