using UnityEngine;

namespace MobileFPS
{
    /// <summary>Put on a collider to route damage to its owner (e.g. heads take extra damage).</summary>
    public class HitBox : MonoBehaviour
    {
        public Health Owner;
        public bool IsHead;
    }
}
