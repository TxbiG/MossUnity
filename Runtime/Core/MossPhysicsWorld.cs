using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityMoss
{
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class MossPhysicsWorld : MonoBehaviour
    {
        [Header("Simulation")]
        [SerializeField] private Vector3 gravity = new Vector3(0f, -9.81f, 0f);
        [SerializeField, Min(1)] private int collisionSteps = 1;
        [SerializeField, Min(1024)] private int maxBodies = 8192;
        [SerializeField, Min(1024)] private int maxBodyPairs = 16384;
        [SerializeField, Min(1024)] private int maxContactConstraints = 4096;
        [SerializeField, Min(1)] private int tempAllocatorMegabytes = 16;
        [SerializeField] private int workerThreads = -1;
        [SerializeField] private bool simulateInFixedUpdate = true;
        [SerializeField] private bool interpolateTransforms = true;
        [SerializeField] private bool logNativeErrors = true;

        private readonly List<MossRigidbody> bodies = new List<MossRigidbody>();
        private readonly List<MossConstraint> constraints = new List<MossConstraint>();
        private readonly Dictionary<ulong, MossRigidbody> bodyById = new Dictionary<ulong, MossRigidbody>();
        private NativePhysicsEvent[] eventBuffer = new NativePhysicsEvent[256];
        private ulong nativeWorld;
        private bool created;

        public Vector3 Gravity { get => gravity; set { gravity = value; if (created) MossNative.Check(MossNative.UM_WorldSetGravity(nativeWorld, new NativeVec3(value)), "set gravity"); } }
        public bool IsCreated => created;
        public ulong NativeWorldId => nativeWorld;
        public uint BodyCount => created ? MossNative.UM_WorldGetBodyCount(nativeWorld) : 0;
        public uint ActiveBodyCount => created ? MossNative.UM_WorldGetActiveBodyCount(nativeWorld) : 0;

        private void Awake() => CreateNativeWorld();
        private void OnEnable()
        {
            if (!created) CreateNativeWorld();
            DiscoverSceneComponents();
        }

        private void CreateNativeWorld()
        {
            if (created) return;
            try
            {
                MossNative.Check(MossNative.UM_Initialize(), "initialise runtime");
                uint abi = MossNative.UM_GetABIVersion();
                if (abi != 0x00050000u) throw new InvalidOperationException($"UnityMoss ABI mismatch. Managed package expects 0x00050000, native plugin reports 0x{abi:X8}.");
                var config = new NativeWorldConfig
                {
                    gravity = new NativeVec3(gravity), maxBodies = (uint)maxBodies,
                    maxBodyPairs = (uint)maxBodyPairs, maxContactConstraints = (uint)maxContactConstraints,
                    tempAllocatorBytes = (uint)(tempAllocatorMegabytes * 1024 * 1024),
                    workerThreads = workerThreads, collisionSteps = collisionSteps
                };
                MossNative.Check(MossNative.UM_CreateWorld(ref config, out nativeWorld), "create world");
                created = true;
            }
            catch (Exception e) { if (logNativeErrors) Debug.LogError(e, this); enabled = false; }
        }

        private void DiscoverSceneComponents()
        {
            foreach (var body in GetComponentsInChildren<MossRigidbody>(true)) if (body != null && body.isActiveAndEnabled) RegisterBody(body);
            foreach (var joint in GetComponentsInChildren<MossConstraint>(true)) if (joint != null && joint.isActiveAndEnabled) RegisterConstraint(joint);
        }

        public void RegisterBody(MossRigidbody body)
        {
            if (body == null || bodies.Contains(body)) return;
            if (body.RequestedWorld != null && body.RequestedWorld != this) return;
            if (body.OwnerWorld != null && body.OwnerWorld != this) return;
            bodies.Add(body);
            if (created) body.CreateNativeBody(this);
        }
        public void UnregisterBody(MossRigidbody body)
        {
            if (body == null) return;
            bodies.Remove(body);
            // Destroy managed joint handles before the native body. The native side also
            // removes dependent constraints defensively, but managed IDs must be reset.
            for (int i = constraints.Count - 1; i >= 0; --i)
            {
                var joint = constraints[i];
                if (joint != null && joint.IsConnectedTo(body)) joint.DestroyNative(this);
            }
            if (body.NativeBodyId != 0)
            {
                bodyById.Remove(body.NativeBodyId);
                if (created) MossNative.UM_BodyDestroy(nativeWorld, body.NativeBodyId);
                body.ClearNativeBody();
            }
        }
        internal void MapBody(ulong id, MossRigidbody body) { if (id != 0) bodyById[id] = body; }

        internal void RebuildBody(MossRigidbody body)
        {
            if (body == null || !bodies.Contains(body)) return;
            for (int i = constraints.Count - 1; i >= 0; --i)
            {
                var joint = constraints[i];
                if (joint != null && joint.IsConnectedTo(body)) joint.DestroyNative(this);
            }
            if (body.NativeBodyId != 0)
            {
                bodyById.Remove(body.NativeBodyId);
                MossNative.Check(MossNative.UM_BodyDestroy(nativeWorld, body.NativeBodyId), "destroy body for rebuild");
                body.ClearNativeBody();
            }
            body.CreateNativeBody(this);
            foreach (var joint in constraints) if (joint != null) joint.TryCreateNative(this);
        }

        /// <summary>Sets a symmetric collision rule between two Moss collision layers (0-15).</summary>
        public void SetLayerCollision(int layerA, int layerB, bool enabled)
        {
            if (layerA < 0 || layerA > 15) throw new ArgumentOutOfRangeException(nameof(layerA), "Collision layer IDs must be between 0 and 15.");
            if (layerB < 0 || layerB > 15) throw new ArgumentOutOfRangeException(nameof(layerB), "Collision layer IDs must be between 0 and 15.");
            if (!created) throw new InvalidOperationException("MossPhysicsWorld is not initialised.");
            MossNative.Check(MossNative.UM_WorldSetLayerCollision(nativeWorld, (uint)layerA, (uint)layerB, (byte)(enabled ? 1 : 0)), "set collision layer pair");
        }

        public void RegisterConstraint(MossConstraint joint)
        {
            if (joint == null || constraints.Contains(joint)) return;
            constraints.Add(joint);
            joint.TryCreateNative(this);
        }
        public void UnregisterConstraint(MossConstraint joint)
        {
            if (joint == null) return;
            constraints.Remove(joint);
            joint.DestroyNative(this);
        }

        private void FixedUpdate()
        {
            if (!created || !simulateInFixedUpdate) return;
            Simulate(Time.fixedDeltaTime);
        }

        public void Simulate(float deltaTime)
        {
            if (!created) return;
            foreach (var body in bodies) if (body != null) body.PrepareForSimulation(deltaTime);
            foreach (var constraint in constraints) if (constraint != null) constraint.TryCreateNative(this);
            try
            {
                MossNative.Check(MossNative.UM_WorldStep(nativeWorld, deltaTime), "simulate");
                foreach (var body in bodies) if (body != null) body.CaptureNativeTransform();
                DispatchEvents();
            }
            catch (Exception e) { if (logNativeErrors) Debug.LogException(e, this); }
        }

        private void Update()
        {
            if (!created || !interpolateTransforms) return;
            float alpha = Time.fixedDeltaTime > 0 ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime) : 1f;
            foreach (var body in bodies) if (body != null) body.ApplyInterpolatedTransform(alpha);
        }

        private void DispatchEvents()
        {
            uint count;
            do
            {
                count = MossNative.UM_PollEvents(nativeWorld, eventBuffer, (uint)eventBuffer.Length);
                for (int i = 0; i < count; ++i)
                {
                    var e = eventBuffer[i];
                    bodyById.TryGetValue(e.bodyA, out var a);
                    bodyById.TryGetValue(e.bodyB, out var b);
                    var message = new MossCollision(a, b, e.userDataA, e.userDataB, e.type);
                    a?.Dispatch(message);
                    b?.Dispatch(message.Reversed());
                }
            } while (count == eventBuffer.Length);
        }

        public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out MossRaycastHit hit)
        {
            hit = default;
            if (!created) return false;
            MossNative.Check(MossNative.UM_Raycast(nativeWorld, new NativeVec3(origin), new NativeVec3(direction), maxDistance, out var nativeHit), "raycast");
            if (nativeHit.hit == 0) return false;
            bodyById.TryGetValue(nativeHit.body, out var body);
            hit = new MossRaycastHit(body, nativeHit.point.ToVector3(), nativeHit.normal.ToVector3(), nativeHit.distance, nativeHit.fraction);
            return true;
        }

        internal ulong CreateConstraint(MossConstraint joint, ulong bodyA, ulong bodyB, NativeConstraint type,
            Vector3 anchorA, Vector3 anchorB, Vector3 axis, float minDistance, float maxDistance)
        {
            if (!created || bodyA == 0 || bodyB == 0) return 0;
            MossNative.Check(MossNative.UM_ConstraintCreate(nativeWorld, bodyA, bodyB, type,
                new NativeVec3(anchorA), new NativeVec3(anchorB), new NativeVec3(axis), minDistance, maxDistance, out ulong constraint), "create constraint");
            return constraint;
        }
        internal void DestroyConstraint(ulong id) { if (created && id != 0) MossNative.UM_ConstraintDestroy(nativeWorld, id); }

        private void OnDestroy()
        {
            if (!created) return;
            foreach (var joint in constraints) if (joint != null) joint.DestroyNative(this);
            constraints.Clear();
            foreach (var body in bodies) if (body != null) body.ClearNativeBody();
            bodyById.Clear(); bodies.Clear();
            MossNative.UM_DestroyWorld(nativeWorld);
            nativeWorld = 0; created = false;
            // Do not call UM_Shutdown: other additive scenes may own independent worlds.
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, transform.position + gravity * 0.25f);
        }
    }
}
