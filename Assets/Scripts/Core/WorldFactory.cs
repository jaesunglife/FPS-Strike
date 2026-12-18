using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MobileFPS
{
    /// <summary>
    /// Builds placeholder geometry from Unity primitives so the project runs with no imported art.
    /// Materials are cloned from the primitive default material, which is always included in builds
    /// (works for the Built-in pipeline and URP alike).
    /// </summary>
    public static class WorldFactory
    {
        static Material baseMaterial;
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

        public static Material Mat(Color color)
        {
            if (cache.TryGetValue(color, out var m) && m != null) return m;
            if (baseMaterial == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMaterial = tmp.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(tmp);
            }
            m = new Material(baseMaterial) { color = color };
            cache[color] = m;
            return m;
        }

        /// <summary>Create a primitive. Position is local to the parent (world if parent is null).</summary>
        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos,
            Vector3 localScale, Color color, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat(color);

            if (!keepCollider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null)
                {
                    c.enabled = false;
                    Object.Destroy(c);
                }
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        public static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Color color,
            bool collider = true)
        {
            return Prim(PrimitiveType.Cube, name, parent, pos, size, color, collider);
        }

        public static Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }
    }
}
