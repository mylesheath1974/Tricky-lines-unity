using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Rigidbody and physics-material names that changed between Unity 2022.3 and Unity 6.
    /// </summary>
    public static class RiderPhysics
    {
        public static Vector3 GetVelocity(Rigidbody body)
        {
            if (body == null) return Vector3.zero;
#if UNITY_6000_0_OR_NEWER
            return body.linearVelocity;
#else
            return body.velocity;
#endif
        }

        public static void SetVelocity(Rigidbody body, Vector3 velocity)
        {
            if (body == null) return;
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = velocity;
#else
            body.velocity = velocity;
#endif
        }

        public static void SetDrag(Rigidbody body, float drag, float angularDrag)
        {
            if (body == null) return;
#if UNITY_6000_0_OR_NEWER
            body.linearDamping = drag;
            body.angularDamping = angularDrag;
#else
            body.drag = drag;
            body.angularDrag = angularDrag;
#endif
        }

        public static void SetLowFriction(Collider collider, float friction)
        {
            if (collider == null) return;
#if UNITY_6000_0_OR_NEWER
            PhysicsMaterial material = new PhysicsMaterial("RagdollSnow");
            material.dynamicFriction = friction;
            material.staticFriction = friction;
            material.bounciness = 0.02f;
            material.frictionCombine = PhysicsMaterialCombine.Minimum;
            material.bounceCombine = PhysicsMaterialCombine.Minimum;
            collider.sharedMaterial = material;
#else
            PhysicMaterial material = new PhysicMaterial("RagdollSnow");
            material.dynamicFriction = friction;
            material.staticFriction = friction;
            material.bounciness = 0.02f;
            material.frictionCombine = PhysicMaterialCombine.Minimum;
            material.bounceCombine = PhysicMaterialCombine.Minimum;
            collider.sharedMaterial = material;
#endif
        }
    }
}
