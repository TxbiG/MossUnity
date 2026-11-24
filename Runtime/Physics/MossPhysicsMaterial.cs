using UnityEngine;

namespace UnityMoss
{
    [CreateAssetMenu(menuName = "UnityMoss/Physics Material", fileName = "MossPhysicsMaterial")]
    public sealed class MossPhysicsMaterial : ScriptableObject
    {
        [SerializeField, Min(0f)] private float friction = 0.2f;
        [SerializeField, Range(0f, 1f)] private float restitution;
        public float Friction => friction;
        public float Restitution => restitution;
    }
}
