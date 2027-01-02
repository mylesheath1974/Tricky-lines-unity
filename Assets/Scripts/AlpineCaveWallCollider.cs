using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// The ice-cave interior mesh was visual only: CourseArtDressing never added a collider,
    /// so riders could carve straight through the tunnel walls. This adds a solid,
    /// low-friction mesh collider on the interior shell so Jett and rivals slide along
    /// the walls and can only leave through the entrance or exit.
    /// </summary>
    public static class AlpineCaveWallCollider
    {
        public const string ColliderName = "IceCaveInteriorWalls";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AfterSceneLoad()
        {
            Ensure();
        }

        public static int Ensure()
        {
            int added = 0;
            var filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var mf in filters)
            {
                if (mf == null || mf.gameObject.name != ColliderName || mf.sharedMesh == null) continue;
                var mc = mf.GetComponent<MeshCollider>();
                if (mc == null)
                {
                    mc = mf.gameObject.AddComponent<MeshCollider>();
                    added++;
                }
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                mc.isTrigger = false;
                mc.enabled = true;
                mc.sharedMaterial = SlideMaterial();
            }
            return added;
        }

        static PhysicsMaterial _slide;
        static PhysicsMaterial SlideMaterial()
        {
            if (_slide != null) return _slide;
            _slide = new PhysicsMaterial("IceCaveWallSlide")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            return _slide;
        }
    }
}
