using UnityEngine;

namespace UnityMoss
{
    public readonly struct MossCollision
    {
        public readonly MossRigidbody ThisBody;
        public readonly MossRigidbody OtherBody;
        public readonly ulong ThisUserData;
        public readonly ulong OtherUserData;
        internal readonly NativeEvent Type;
        public bool IsTrigger => Type == NativeEvent.TriggerEnter || Type == NativeEvent.TriggerStay || Type == NativeEvent.TriggerExit;
        public bool IsEnter => Type == NativeEvent.CollisionEnter || Type == NativeEvent.TriggerEnter;
        public bool IsStay => Type == NativeEvent.CollisionStay || Type == NativeEvent.TriggerStay;
        public bool IsExit => Type == NativeEvent.CollisionExit || Type == NativeEvent.TriggerExit;
        internal MossCollision(MossRigidbody a, MossRigidbody b, ulong userA, ulong userB, NativeEvent type)
        { ThisBody=a; OtherBody=b; ThisUserData=userA; OtherUserData=userB; Type=type; }
        internal MossCollision Reversed() => new MossCollision(OtherBody, ThisBody, OtherUserData, ThisUserData, Type);
    }

    public readonly struct MossRaycastHit
    {
        public readonly MossRigidbody Rigidbody;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        public readonly float Distance;
        public readonly float Fraction;
        public MossRaycastHit(MossRigidbody body, Vector3 point, Vector3 normal, float distance, float fraction)
        { Rigidbody=body; Point=point; Normal=normal; Distance=distance; Fraction=fraction; }
    }
}
