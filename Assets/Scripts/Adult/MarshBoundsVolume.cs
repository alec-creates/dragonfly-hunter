using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A safety net past the marsh's invisible walls and under its floor: a flying player that ends up inside this
    /// trigger (squeezed past a wall, knocked through the ground) is put back at the nearest point of the play area,
    /// at a safe height, with its momentum cleared. Only this machine's own flyer is moved; other players' puppets
    /// are kinematic and follow their owner.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class MarshBoundsVolume : MonoBehaviour
    {
        [Tooltip("Centre of the play area a player is returned into.")]
        [SerializeField] private Vector3 playCentre = Vector3.zero;
        [Tooltip("Half size of the play area on X and Z.")]
        [SerializeField] private Vector2 playHalfSize = new Vector2(36f, 106f);
        [Tooltip("Heights a returned player is kept between.")]
        [SerializeField] private Vector2 returnHeight = new Vector2(3f, 20f);

        public void Configure(Vector3 centre, Vector2 halfSize, Vector2 heights)
        {
            playCentre = centre;
            playHalfSize = halfSize;
            returnHeight = heights;
        }

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other) => Return(other);

        private void OnTriggerStay(Collider other) => Return(other);

        private void Return(Collider other)
        {
            Rigidbody body = other.attachedRigidbody;
            if (body == null || body.isKinematic) return;
            if (!body.TryGetComponent(out DragonflyController _) && !body.TryGetComponent(out MothController _)) return;

            Vector3 p = body.position;
            p.x = Mathf.Clamp(p.x, playCentre.x - playHalfSize.x, playCentre.x + playHalfSize.x);
            p.z = Mathf.Clamp(p.z, playCentre.z - playHalfSize.y, playCentre.z + playHalfSize.y);
            p.y = Mathf.Clamp(p.y, returnHeight.x, returnHeight.y);
            body.position = p;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }
}
