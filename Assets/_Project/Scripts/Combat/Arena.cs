using UnityEngine;

namespace MaouSama.Combat
{
    /// <summary>Les limites de l'arène : personne ne sort entre MinX et MaxX.</summary>
    public sealed class Arena : MonoBehaviour
    {
        [SerializeField] private float minX = -9f;
        [SerializeField] private float maxX = 9f;
        [SerializeField] private float groundY = 0f;

        public float MinX => minX;
        public float MaxX => maxX;
        public float GroundY => groundY;

        public float Clamp(float x, float halfWidth) => Mathf.Clamp(x, minX + halfWidth, maxX - halfWidth);

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(minX, groundY), new Vector3(minX, groundY + 6f));
            Gizmos.DrawLine(new Vector3(maxX, groundY), new Vector3(maxX, groundY + 6f));
        }
    }
}
