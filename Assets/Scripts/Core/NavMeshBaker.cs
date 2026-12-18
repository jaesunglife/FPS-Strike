using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MobileFPS
{
    /// <summary>Bakes a NavMesh at runtime from the generated level's colliders (no AI Navigation package needed).</summary>
    public static class NavMeshBaker
    {
        public static NavMeshData Bake(Bounds bounds)
        {
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero,
                Quaternion.identity);
            if (data == null)
            {
                Debug.LogError("[MobileFPS] NavMesh bake failed.");
                return null;
            }
            NavMesh.AddNavMeshData(data);
            return data;
        }
    }
}
