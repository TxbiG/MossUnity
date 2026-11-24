# Runtime API overview

## Scene components

- `MossPhysicsWorld`: owns a Moss world, fixed-step execution, world gravity, collision matrix, event polling and raycasts.
- `MossRigidbody`: owns a native body and provides body type, mass-at-creation, force, impulse, velocity and gravity-factor operations.
- `MossCollider`: base component for collider trigger/centre configuration.
- `MossBoxCollider`, `MossSphereCollider`, `MossCapsuleCollider`: primitive collider shapes.
- `MossMeshCollider`: one-submesh static triangle mesh collider.
- `MossPhysicsMaterial`: friction and restitution values baked into newly-created bodies.
- `MossFixedJoint`, `MossHingeJoint`, `MossDistanceJoint`, `MossPointJoint`: supported two-body constraints.
- `MossCharacterController`: minimal kinematic capsule motor.
- `MossVehicleMotor`: basic force-based drive/brake helper.
- `MossCollisionRelay`: optional SendMessage adapter for Moss collision and trigger events.

## Rigidbody example

```csharp
using UnityEngine;
using UnityMoss;

public sealed class ApplyMossImpulse : MonoBehaviour
{
    [SerializeField] private MossRigidbody body;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
            body.AddImpulse(Vector3.up * 5f);
    }
}
```

## Raycast example

```csharp
using UnityEngine;
using UnityMoss;

public sealed class MossRaycastExample : MonoBehaviour
{
    [SerializeField] private MossPhysicsWorld world;

    private void Update()
    {
        if (world.Raycast(transform.position, transform.forward, 20f, out MossRaycastHit hit))
            Debug.DrawLine(transform.position, hit.Point, Color.green);
    }
}
```

## Collision matrix

```csharp
// Disable collisions between layers 2 and 5. The rule is symmetric.
world.SetLayerCollision(2, 5, false);
```

## Body rebuild

Collider geometry and scale are baked at body creation. After changing these values at runtime:

```csharp
body.RebuildNativeBody();
```

The body is destroyed and recreated. Dependent joints are destroyed and recreated after the body is registered again. Rebuilding resets current native velocity and solver state.

## Event handling

Subscribe to `MossRigidbody.CollisionEnter`, `CollisionStay`, `CollisionExit`, `TriggerEnter`, `TriggerStay` and `TriggerExit`. The `MossCollision` value carries `ThisBody`, `OtherBody`, `ThisUserData`, `OtherUserData`, and `IsTrigger`/`IsEnter`/`IsStay`/`IsExit` flags.

## ABI functions

The public C ABI is declared in `Native/include/UnityMoss/UnityMossAPI.h`. It includes runtime initialization, world management, body creation/destruction and transforms, forces/impulses/velocity, friction/restitution/gravity-factor setters, mesh body creation, raycast, event polling, collision-layer pairs and constraints. The managed declarations in `Runtime/Core/MossNative.cs` must stay layout- and version-compatible with this header.
