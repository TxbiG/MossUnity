using UnityEngine;

namespace UnityMoss
{
    public abstract class MossConstraint : MonoBehaviour
    {
        [SerializeField] private MossRigidbody connectedBody;
        [SerializeField] private Vector3 anchor;
        [SerializeField] private Vector3 connectedAnchor;
        [SerializeField] private bool autoConfigureConnectedAnchor = true;
        private MossPhysicsWorld world;
        private ulong nativeConstraint;
        protected abstract NativeConstraint ConstraintType { get; }
        protected virtual float MinimumDistance => -1f;
        protected virtual float MaximumDistance => -1f;
        protected virtual Vector3 Axis => transform.up;
        public MossRigidbody ConnectedBody { get => connectedBody; set { connectedBody=value; Recreate(); } }
        public Vector3 Anchor { get => anchor; set { anchor=value; Recreate(); } }
        public Vector3 ConnectedAnchor { get => connectedAnchor; set { connectedAnchor=value; Recreate(); } }
        protected Vector3 WorldAnchor => transform.TransformPoint(anchor);
        protected Vector3 WorldConnectedAnchor => connectedBody != null ? connectedBody.transform.TransformPoint(autoConfigureConnectedAnchor ? Vector3.zero : connectedAnchor) : connectedAnchor;

        private void OnEnable()
        {
            world = GetComponentInParent<MossPhysicsWorld>();
            if (world == null)
            {
                var ownBody = GetComponent<MossRigidbody>();
                world = ownBody != null ? ownBody.OwnerWorld : null;
            }
            if (world == null)
            {
                var candidates = FindObjectsOfType<MossPhysicsWorld>();
                if (candidates.Length == 1) world = candidates[0];
            }
            world?.RegisterConstraint(this);
        }
        private void OnDisable() { world?.UnregisterConstraint(this); world=null; }
        internal void TryCreateNative(MossPhysicsWorld owner)
        {
            if (nativeConstraint != 0 || owner == null) return;
            var bodyA = GetComponent<MossRigidbody>();
            if (bodyA == null || connectedBody == null || !bodyA.IsCreated || !connectedBody.IsCreated) return;
            if (bodyA.OwnerWorld != owner || connectedBody.OwnerWorld != owner) return;
            nativeConstraint = owner.CreateConstraint(this, bodyA.NativeBodyId, connectedBody.NativeBodyId,
                ConstraintType, WorldAnchor, WorldConnectedAnchor, Axis, MinimumDistance, MaximumDistance);
            world = owner;
        }
        internal bool IsConnectedTo(MossRigidbody body)
        {
            var ownBody = GetComponent<MossRigidbody>();
            return ownBody == body || connectedBody == body;
        }
        internal void DestroyNative(MossPhysicsWorld owner)
        { if (nativeConstraint != 0) owner?.DestroyConstraint(nativeConstraint); nativeConstraint=0; }
        private void Recreate() { if (world != null) { DestroyNative(world); TryCreateNative(world); } }
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(WorldAnchor, 0.06f);
            Gizmos.DrawLine(WorldAnchor, WorldConnectedAnchor);
            Gizmos.DrawSphere(WorldConnectedAnchor, 0.06f);
        }
    }

    [AddComponentMenu("Physics/Moss Fixed Joint")]
    public sealed class MossFixedJoint : MossConstraint { protected override NativeConstraint ConstraintType => NativeConstraint.Fixed; }

    [AddComponentMenu("Physics/Moss Hinge Joint")]
    public sealed class MossHingeJoint : MossConstraint
    {
        [SerializeField] private Vector3 axis = Vector3.up;
        protected override NativeConstraint ConstraintType => NativeConstraint.Hinge;
        protected override Vector3 Axis => transform.TransformDirection(axis).normalized;
    }

    [AddComponentMenu("Physics/Moss Distance Joint")]
    public sealed class MossDistanceJoint : MossConstraint
    {
        [SerializeField, Min(0f)] private float minDistance;
        [SerializeField, Min(0f)] private float maxDistance = 1f;
        protected override NativeConstraint ConstraintType => NativeConstraint.Distance;
        protected override float MinimumDistance => minDistance;
        protected override float MaximumDistance => maxDistance;
    }

    [AddComponentMenu("Physics/Moss Point Joint")]
    public sealed class MossPointJoint : MossConstraint { protected override NativeConstraint ConstraintType => NativeConstraint.Point; }
}
