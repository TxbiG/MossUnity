# UnityMoss architecture

## Ownership model

Unity owns scene objects, serialized components, user interaction and rendering. The UnityMoss C# runtime converts component state into POD requests. `UnityMoss` (the native C++17 plugin) owns Moss physics worlds, bodies, shapes, constraints and event collection. Moss owns simulation and collision response.

```text
Unity scene / GameObjects
        |  MossRigidbody, MossCollider, MossConstraint
        v
C# runtime (P/Invoke)
        |  stable UM_* C ABI
        v
UnityMoss native plugin (C++17)
        |  Moss public C++ API
        v
Moss Framework Physics
```

There is no MossSharp dependency. The C# code does not reimplement the solver.

## World lifecycle

Each `MossPhysicsWorld` owns one native `UM_WorldID`. Each managed `MossRigidbody` maps to one native `UM_BodyID`; each managed constraint maps to one `UM_ConstraintID`. Destroying a body first destroys dependent managed constraints, then removes the native body. World destruction releases remaining constraints, bodies and Moss simulation resources.

The integration expects scene objects and ABI calls to be managed from Unity's main thread. Moss may dispatch simulation work to its own internal job threads. Contact callbacks only append to a mutex-protected native collection; C# events are dispatched when the main thread polls after the simulation step.

## Coordinate conversion

Unity's left-handed world coordinates are reflected across Z at the native boundary. The adapter converts position, direction, quaternion and mesh triangle winding in one place. Do not add additional coordinate flips in gameplay scripts. Collider geometry is baked using the GameObject's lossy scale at creation time; changing scale or geometry requires `RebuildNativeBody()`.

## Collision layers

The ABI exposes 16 collision layers (0–15). The native pair filter stores a symmetric 16-bit row mask for each layer. All pairs collide by default. `MossPhysicsWorld.SetLayerCollision(a, b, false)` disables the pair in both directions. The broadphase adapter maps layer 0 to one broadphase bucket and layers 1–15 to the other; collision correctness is governed by the object-layer pair matrix.

## PhysX coexistence

UnityMoss does not replace Unity's internal physics backend. Unity `Rigidbody`/`Collider` components continue to use PhysX; `MossRigidbody`/`MossCollider` components use Moss. Avoid attaching both kinds to the same physical object. Cross-system contact/force exchange is an explicit future bridge, not implicit collision sharing.

## ABI rules

- All exported functions use `extern "C"` and the `UM_` prefix.
- ABI structs contain only fixed-width integers and floats; no STL, Moss objects, references or C++ exceptions cross the boundary.
- Native failures return `UM_Result`; `UM_GetLastError()` provides a thread-local diagnostic string.
- Handles are opaque 64-bit values and must only be used with the world that created them.
- Bump `UM_ABI_VERSION` for binary-incompatible layout or semantic changes and keep C# checks in sync.
