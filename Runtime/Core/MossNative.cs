using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace UnityMoss
{
    internal enum NativeResult : int { Ok = 0, InvalidArgument = 1, NotFound = 2, OutOfMemory = 3, Unsupported = 4, InternalError = 5 }
    internal enum NativeShape : int { Box = 0, Sphere = 1, Capsule = 2, Mesh = 3 }
    internal enum NativeMotion : int { Static = 0, Kinematic = 1, Dynamic = 2 }
    internal enum NativeConstraint : int { Fixed = 0, Hinge = 1, Distance = 2, Point = 3 }
    internal enum NativeEvent : int { CollisionEnter = 0, CollisionStay = 1, CollisionExit = 2, TriggerEnter = 3, TriggerStay = 4, TriggerExit = 5 }

    [StructLayout(LayoutKind.Sequential)] internal struct NativeVec3 { public float x, y, z; public NativeVec3(Vector3 v) { x=v.x; y=v.y; z=v.z; } public Vector3 ToVector3() => new Vector3(x,y,z); }
    [StructLayout(LayoutKind.Sequential)] internal struct NativeQuat { public float x,y,z,w; public NativeQuat(Quaternion q) { x=q.x; y=q.y; z=q.z; w=q.w; } public Quaternion ToQuaternion() => new Quaternion(x,y,z,w); }
    [StructLayout(LayoutKind.Sequential)] internal struct NativeWorldConfig
    {
        public NativeVec3 gravity;
        public uint maxBodies, maxBodyPairs, maxContactConstraints, tempAllocatorBytes;
        public int workerThreads, collisionSteps;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct NativeBodyConfig
    {
        public NativeShape shapeType;
        public NativeMotion motionType;
        public NativeVec3 position;
        public NativeQuat rotation;
        public NativeVec3 size;
        public float mass, friction, restitution, linearDamping, angularDamping, gravityFactor;
        public uint objectLayer;
        public byte isTrigger, allowSleeping;
        public byte reserved0, reserved1;
        public ulong userData;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct NativeTransform { public NativeVec3 position; public NativeQuat rotation; }
    [StructLayout(LayoutKind.Sequential)] internal struct NativeRaycastHit
    {
        public byte hit; public byte r0,r1,r2,r3,r4,r5,r6;
        public ulong body, userData;
        public float distance, fraction;
        public NativeVec3 point, normal;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct NativePhysicsEvent
    {
        public NativeEvent type;
        public uint reserved;
        public ulong bodyA, bodyB, userDataA, userDataB;
    }

    internal static class MossNative
    {
#if UNITY_IOS && !UNITY_EDITOR
        // Unity links iOS static native plugins into the final application binary.
        private const string Library = "__Internal";
#else
        private const string Library = "UnityMoss";
#endif
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern uint UM_GetABIVersion();
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] private static extern IntPtr UM_GetLastError();
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_Initialize();
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern void UM_Shutdown();
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_CreateWorld(ref NativeWorldConfig config, out ulong world);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_DestroyWorld(ulong world);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_WorldSetGravity(ulong world, NativeVec3 gravity);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_WorldStep(ulong world, float deltaTime);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern uint UM_WorldGetBodyCount(ulong world);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern uint UM_WorldGetActiveBodyCount(ulong world);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_WorldSetLayerCollision(ulong world, uint layerA, uint layerB, byte enabled);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodyCreate(ulong world, ref NativeBodyConfig config, out ulong body);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodyCreateMesh(ulong world, ref NativeBodyConfig config, [In] float[] verticesXYZ, uint vertexCount, [In] uint[] indices, uint indexCount, out ulong body);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodyDestroy(ulong world, ulong body);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodyGetTransform(ulong world, ulong body, out NativeTransform transform);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodySetTransform(ulong world, ulong body, NativeTransform transform, byte activate);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodySetMotionType(ulong world, ulong body, NativeMotion motionType);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodyMoveKinematic(ulong world, ulong body, NativeTransform transform, float deltaTime);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodySetLinearVelocity(ulong world, ulong body, NativeVec3 velocity);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodyGetLinearVelocity(ulong world, ulong body, out NativeVec3 velocity);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodyAddForce(ulong world, ulong body, NativeVec3 force);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodyAddImpulse(ulong world, ulong body, NativeVec3 impulse);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodySetFriction(ulong world, ulong body, float friction);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodySetRestitution(ulong world, ulong body, float restitution);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_BodySetGravityFactor(ulong world, ulong body, float factor);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_Raycast(ulong world, NativeVec3 origin, NativeVec3 direction, float maxDistance, out NativeRaycastHit hit);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern uint UM_PollEvents(ulong world, [Out] NativePhysicsEvent[] events, uint capacity);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_ConstraintCreate(ulong world, ulong bodyA, ulong bodyB, NativeConstraint type, NativeVec3 anchorA, NativeVec3 anchorB, NativeVec3 axis, float minDistance, float maxDistance, out ulong constraint);
        [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] internal static extern NativeResult UM_ConstraintDestroy(ulong world, ulong constraint);

        internal static void Check(NativeResult result, string operation)
        {
            if (result == NativeResult.Ok) return;
            string detail = Marshal.PtrToStringAnsi(UM_GetLastError());
            throw new InvalidOperationException($"UnityMoss {operation} failed ({result}): {detail ?? "No native diagnostic was provided."}");
        }
    }
}
