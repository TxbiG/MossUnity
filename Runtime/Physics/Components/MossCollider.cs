using System;
using UnityEngine;

namespace UnityMoss
{
    [Serializable]
    internal struct MossShapeData
    {
        public NativeShape Type;
        public Vector3 Size;
        public Vector3 Center;
        public Quaternion Rotation;
        public float[] MeshVertices;
        public uint[] MeshIndices;
        public static MossShapeData Box(Vector3 size) => new MossShapeData { Type=NativeShape.Box, Size=size, Rotation=Quaternion.identity };
    }

    public abstract class MossCollider : MonoBehaviour
    {
        [SerializeField] private bool isTrigger;
        [SerializeField] private Vector3 center;
        public bool IsTrigger { get => isTrigger; set => isTrigger = value; }
        public Vector3 Center { get => center; set => center = value; }
        internal abstract MossShapeData BuildShape();

        protected Vector3 ScaledCenter => Vector3.Scale(center, transform.lossyScale);
    }

    [AddComponentMenu("Physics/Moss Box Collider")]
    public sealed class MossBoxCollider : MossCollider
    {
        [SerializeField] private Vector3 size = Vector3.one;
        public Vector3 Size { get => size; set => size = value; }
        internal override MossShapeData BuildShape() => new MossShapeData
        {
            Type = NativeShape.Box,
            Size = Vector3.Scale(size, Abs(transform.lossyScale)),
            Center = ScaledCenter,
            Rotation = Quaternion.identity
        };
        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        private void OnDrawGizmos() { Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, transform.lossyScale); Gizmos.color = IsTrigger ? new Color(1f,.6f,0f,.7f) : Color.green; Gizmos.DrawWireCube(Center, Size); }
    }

    [AddComponentMenu("Physics/Moss Sphere Collider")]
    public sealed class MossSphereCollider : MossCollider
    {
        [SerializeField, Min(0.001f)] private float radius = 0.5f;
        public float Radius { get => radius; set => radius = Mathf.Max(0.001f, value); }
        internal override MossShapeData BuildShape()
        {
            Vector3 s = transform.lossyScale;
            return new MossShapeData { Type=NativeShape.Sphere, Size=new Vector3(radius * Mathf.Max(Mathf.Abs(s.x),Mathf.Abs(s.y),Mathf.Abs(s.z)),0,0), Center=ScaledCenter, Rotation=Quaternion.identity };
        }
        private void OnDrawGizmos() { Gizmos.color = IsTrigger ? new Color(1f,.6f,0f,.7f) : Color.green; Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, transform.lossyScale); Gizmos.DrawWireSphere(Center, Radius); }
    }

    [AddComponentMenu("Physics/Moss Capsule Collider")]
    public sealed class MossCapsuleCollider : MossCollider
    {
        [SerializeField, Min(0.001f)] private float radius = 0.5f;
        [SerializeField, Min(0.002f)] private float height = 2f;
        [SerializeField] private int direction = 1;
        public float Radius { get => radius; set => radius = Mathf.Max(0.001f,value); }
        public float Height { get => height; set => height = Mathf.Max(0.002f,value); }
        public int Direction { get => direction; set => direction = Mathf.Clamp(value,0,2); }
        internal override MossShapeData BuildShape()
        {
            Vector3 s = transform.lossyScale;
            float axial = Mathf.Abs(direction == 0 ? s.x : direction == 1 ? s.y : s.z);
            float radial = direction == 0 ? Mathf.Max(Mathf.Abs(s.y),Mathf.Abs(s.z)) : direction == 1 ? Mathf.Max(Mathf.Abs(s.x),Mathf.Abs(s.z)) : Mathf.Max(Mathf.Abs(s.x),Mathf.Abs(s.y));
            float r = radius * radial;
            float h = Mathf.Max(2f*r, height * axial);
            Quaternion align = direction == 0 ? Quaternion.FromToRotation(Vector3.up, Vector3.right) : direction == 2 ? Quaternion.FromToRotation(Vector3.up, Vector3.forward) : Quaternion.identity;
            return new MossShapeData { Type=NativeShape.Capsule, Size=new Vector3(r, Mathf.Max(0f,h-2f*r),0), Center=ScaledCenter, Rotation=align };
        }
        private void OnDrawGizmos() { Gizmos.color = IsTrigger ? new Color(1f,.6f,0f,.7f) : Color.green; Gizmos.DrawWireSphere(transform.TransformPoint(Center), Radius); }
    }

    [AddComponentMenu("Physics/Moss Mesh Collider")]
    public sealed class MossMeshCollider : MossCollider
    {
        [SerializeField] private Mesh sharedMesh;
        [SerializeField] private bool convex;
        public Mesh SharedMesh { get => sharedMesh; set => sharedMesh = value; }
        public bool Convex { get => convex; set => convex = value; }
        internal override MossShapeData BuildShape()
        {
            if (sharedMesh == null) throw new InvalidOperationException("MossMeshCollider requires a mesh.");
            if (convex) throw new NotSupportedException("Convex mesh cooking is not included in this first native bridge. Use a box/sphere/capsule or a pre-cooked convex shape in a later extension.");
            if (sharedMesh.subMeshCount != 1) throw new NotSupportedException("MossMeshCollider currently expects one triangle submesh.");
            var source = sharedMesh.vertices;
            var tris = sharedMesh.triangles;
            var scale = transform.lossyScale;
            var vertices = new float[source.Length * 3];
            for (int i=0;i<source.Length;i++)
            {
                Vector3 p = Vector3.Scale(source[i], scale);
                vertices[i*3]=p.x; vertices[i*3+1]=p.y; vertices[i*3+2]=p.z;
            }
            var indices = new uint[tris.Length];
            for (int i=0;i<tris.Length;i++) indices[i]=(uint)tris[i];
            return new MossShapeData { Type=NativeShape.Mesh, Size=Vector3.one, Center=ScaledCenter, Rotation=Quaternion.identity, MeshVertices=vertices, MeshIndices=indices };
        }
        private void OnDrawGizmosSelected() { if (sharedMesh != null) { Gizmos.color = new Color(0f,1f,1f,.15f); Gizmos.matrix = transform.localToWorldMatrix; Gizmos.DrawMesh(sharedMesh); } }
    }
}
