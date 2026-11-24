using System;
using UnityEngine;

namespace UnityMoss
{
    public enum MossBodyType { Static, Kinematic, Dynamic }

    [DisallowMultipleComponent]
    public sealed class MossRigidbody : MonoBehaviour
    {
        [SerializeField] private MossBodyType bodyType = MossBodyType.Dynamic;
        [SerializeField, Min(0.0001f)] private float mass = 1f;
        [SerializeField, Min(0f)] private float linearDamping = 0.05f;
        [SerializeField, Min(0f)] private float angularDamping = 0.05f;
        [SerializeField] private float gravityFactor = 1f;
        [SerializeField] private bool allowSleeping = true;
        [SerializeField, Range(0, 15)] private int objectLayer = 1;
        [SerializeField] private MossPhysicsMaterial physicsMaterial;
        [SerializeField] private MossPhysicsWorld worldOverride;
        [SerializeField] private bool syncTransform = true;

        private MossPhysicsWorld world;
        private Vector3 previousPosition, currentPosition;
        private Quaternion previousRotation, currentRotation;
        private bool hasTransform;
        private MossShapeData cachedShape;
        private Vector3 lastStaticPosition;
        private Quaternion lastStaticRotation;
        internal ulong NativeBodyId { get; private set; }
        internal MossPhysicsWorld OwnerWorld => world;
        internal MossPhysicsWorld RequestedWorld => worldOverride;
        public MossBodyType BodyType
        {
            get => bodyType;
            set
            {
                if (bodyType == value) return;
                if (IsCreated && cachedShape.Type == NativeShape.Mesh && value != MossBodyType.Static)
                    throw new InvalidOperationException("Moss triangle mesh colliders are static-only.");
                bodyType = value;
                if (IsCreated)
                {
                    var nativeType = value == MossBodyType.Static ? NativeMotion.Static : value == MossBodyType.Kinematic ? NativeMotion.Kinematic : NativeMotion.Dynamic;
                    MossNative.Check(MossNative.UM_BodySetMotionType(world.NativeWorldId, NativeBodyId, nativeType), "change body type");
                    hasTransform = false;
                    if (value == MossBodyType.Dynamic) CaptureNativeTransform();
                }
            }
        }
        /// <summary>Mass baked into the native body when it is created. Set this before enabling the component.</summary>
        public float Mass
        {
            get => mass;
            set
            {
                if (IsCreated) throw new InvalidOperationException("Mass is baked at body creation. Disable the component, change Mass, then re-enable it.");
                mass = Mathf.Max(0.0001f, value);
            }
        }
        public bool IsCreated => NativeBodyId != 0;
        public event Action<MossCollision> CollisionEnter, CollisionStay, CollisionExit;
        public event Action<MossCollision> TriggerEnter, TriggerStay, TriggerExit;

        private void OnEnable()
        {
            world = worldOverride != null ? worldOverride : GetComponentInParent<MossPhysicsWorld>();
            if (world == null)
            {
                var candidates = FindObjectsOfType<MossPhysicsWorld>();
                if (candidates.Length == 1) world = candidates[0];
            }
            if (world != null) world.RegisterBody(this);
        }
        private void OnDisable() { world?.UnregisterBody(this); world = null; }

        internal void CreateNativeBody(MossPhysicsWorld owner)
        {
            if (NativeBodyId != 0 || owner == null || !owner.IsCreated) return;
            var collider = GetComponent<MossCollider>();
            cachedShape = collider != null ? collider.BuildShape() : MossShapeData.Box(Vector3.one);
            var shape = cachedShape;
            var config = new NativeBodyConfig
            {
                shapeType = shape.Type,
                motionType = bodyType == MossBodyType.Static ? NativeMotion.Static : bodyType == MossBodyType.Kinematic ? NativeMotion.Kinematic : NativeMotion.Dynamic,
                position = new NativeVec3(transform.position + transform.rotation * shape.Center),
                rotation = new NativeQuat(transform.rotation * shape.Rotation),
                size = new NativeVec3(shape.Size), mass = mass,
                friction = physicsMaterial != null ? physicsMaterial.Friction : 0.2f,
                restitution = physicsMaterial != null ? physicsMaterial.Restitution : 0f,
                linearDamping = linearDamping, angularDamping = angularDamping,
                gravityFactor = gravityFactor, objectLayer = (uint)objectLayer,
                isTrigger = (byte)(collider != null && collider.IsTrigger ? 1 : 0),
                allowSleeping = (byte)(allowSleeping ? 1 : 0), userData = (ulong)GetInstanceID()
            };
            NativeResult result;
            if (shape.Type == NativeShape.Mesh)
            {
                result = MossNative.UM_BodyCreateMesh(owner.NativeWorldId, ref config, shape.MeshVertices, (uint)(shape.MeshVertices.Length / 3), shape.MeshIndices, (uint)shape.MeshIndices.Length, out ulong body);
                if (result != NativeResult.Ok) MossNative.Check(result, "create mesh body");
                NativeBodyId = body;
            }
            else
            {
                result = MossNative.UM_BodyCreate(owner.NativeWorldId, ref config, out ulong body);
                if (result != NativeResult.Ok) MossNative.Check(result, "create body");
                NativeBodyId = body;
            }
            world = owner;
            world.MapBody(NativeBodyId, this);
            lastStaticPosition = transform.position; lastStaticRotation = transform.rotation;
            CaptureNativeTransform();
        }

        internal void ClearNativeBody() { NativeBodyId = 0; hasTransform = false; cachedShape = default; world = null; }
        internal void PrepareForSimulation(float deltaTime)
        {
            if (NativeBodyId == 0 || !syncTransform) return;
            var shape = cachedShape;
            var pose = new NativeTransform { position = new NativeVec3(transform.position + transform.rotation * shape.Center), rotation = new NativeQuat(transform.rotation * shape.Rotation) };
            if (bodyType == MossBodyType.Kinematic)
                MossNative.Check(MossNative.UM_BodyMoveKinematic(world.NativeWorldId, NativeBodyId, pose, deltaTime), "move kinematic body");
            else if (bodyType == MossBodyType.Static && (transform.position != lastStaticPosition || transform.rotation != lastStaticRotation))
            {
                MossNative.Check(MossNative.UM_BodySetTransform(world.NativeWorldId, NativeBodyId, pose, 0), "move static body");
                lastStaticPosition = transform.position; lastStaticRotation = transform.rotation;
            }
        }
        internal void CaptureNativeTransform()
        {
            if (NativeBodyId == 0 || bodyType != MossBodyType.Dynamic || !syncTransform) return;
            if (MossNative.UM_BodyGetTransform(world.NativeWorldId, NativeBodyId, out var pose) != NativeResult.Ok) return;
            Quaternion bodyRotation = pose.rotation.ToQuaternion();
            Quaternion objectRotation = bodyRotation * Quaternion.Inverse(cachedShape.Rotation);
            Vector3 objectPosition = pose.position.ToVector3() - objectRotation * cachedShape.Center;
            previousPosition = hasTransform ? currentPosition : objectPosition;
            previousRotation = hasTransform ? currentRotation : objectRotation;
            currentPosition = objectPosition; currentRotation = objectRotation;
            hasTransform = true;
        }
        internal void ApplyInterpolatedTransform(float alpha)
        {
            if (!hasTransform || bodyType != MossBodyType.Dynamic || !syncTransform) return;
            transform.SetPositionAndRotation(Vector3.Lerp(previousPosition, currentPosition, alpha), Quaternion.Slerp(previousRotation, currentRotation, alpha));
        }

        public void AddForce(Vector3 force) { EnsureCreated(); MossNative.Check(MossNative.UM_BodyAddForce(world.NativeWorldId, NativeBodyId, new NativeVec3(force)), "add force"); }
        public void AddImpulse(Vector3 impulse) { EnsureCreated(); MossNative.Check(MossNative.UM_BodyAddImpulse(world.NativeWorldId, NativeBodyId, new NativeVec3(impulse)), "add impulse"); }
        public void SetLinearVelocity(Vector3 velocity) { EnsureCreated(); MossNative.Check(MossNative.UM_BodySetLinearVelocity(world.NativeWorldId, NativeBodyId, new NativeVec3(velocity)), "set velocity"); }
        public Vector3 GetLinearVelocity() { EnsureCreated(); MossNative.Check(MossNative.UM_BodyGetLinearVelocity(world.NativeWorldId, NativeBodyId, out var v), "get velocity"); return v.ToVector3(); }
        public void SetGravityFactor(float factor) { gravityFactor = factor; if (IsCreated) MossNative.Check(MossNative.UM_BodySetGravityFactor(world.NativeWorldId, NativeBodyId, factor), "set gravity factor"); }
        /// <summary>Recreates this native body so changed collider geometry, scale or creation-only settings take effect.</summary>
        public void RebuildNativeBody()
        {
            if (world == null) throw new InvalidOperationException("The body is not registered with a MossPhysicsWorld.");
            world.RebuildBody(this);
        }
        private void EnsureCreated() { if (!IsCreated || world == null) throw new InvalidOperationException("MossRigidbody is not registered with an active MossPhysicsWorld."); }

        internal void Dispatch(MossCollision message)
        {
            if (message.IsTrigger)
            {
                switch (message.Type) { case NativeEvent.TriggerEnter: TriggerEnter?.Invoke(message); break; case NativeEvent.TriggerStay: TriggerStay?.Invoke(message); break; case NativeEvent.TriggerExit: TriggerExit?.Invoke(message); break; }
            }
            else
            {
                switch (message.Type) { case NativeEvent.CollisionEnter: CollisionEnter?.Invoke(message); break; case NativeEvent.CollisionStay: CollisionStay?.Invoke(message); break; case NativeEvent.CollisionExit: CollisionExit?.Invoke(message); break; }
            }
        }
    }
}
