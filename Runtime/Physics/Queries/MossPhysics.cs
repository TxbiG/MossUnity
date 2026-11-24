using UnityEngine;

namespace UnityMoss
{
    public static class MossPhysics
    {
        public static bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out MossRaycastHit hit)
        {
            var world = Object.FindObjectOfType<MossPhysicsWorld>();
            if (world == null) { hit = default; return false; }
            return world.Raycast(origin, direction, maxDistance, out hit);
        }

        public static bool Raycast(Vector3 origin, Vector3 direction, out MossRaycastHit hit)
            => Raycast(origin, direction, float.MaxValue, out hit);
    }
}
