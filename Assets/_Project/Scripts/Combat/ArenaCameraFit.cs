using UnityEngine;

namespace MaouSama.Combat
{
    /// <summary>
    /// Règle le zoom de la caméra pour que toute l'arène (d'un mur à l'autre) soit visible,
    /// quelle que soit la taille de la fenêtre de jeu. Gère aussi les tremblements d'écran.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ArenaCameraFit : MonoBehaviour
    {
        [SerializeField] private Arena arena;
        [SerializeField, Tooltip("Zoom minimal (hauteur visible / 2)")] private float minSize = 5.5f;
        [SerializeField, Tooltip("Marge de chaque côté, en unités")] private float margin = 0.6f;

        private Camera cam;
        private float shakeTimer, shakeDuration, shakeStrength;

        private void Awake() => cam = GetComponent<Camera>();

        /// <summary>Fait trembler l'écran (ex. un gros coup).</summary>
        public void Shake(float strength, float duration)
        {
            if (strength < shakeStrength && shakeTimer > 0f) return;
            shakeStrength = strength;
            shakeDuration = shakeTimer = duration;
        }

        private void LateUpdate()
        {
            if (arena == null || cam.aspect <= 0f) return;
            float halfWidth = (arena.MaxX - arena.MinX) / 2f + margin;
            cam.orthographicSize = Mathf.Max(minSize, halfWidth / cam.aspect);

            // On garde le sol en bas de l'écran : le haut de la caméra s'agrandit, pas le bas.
            Vector3 p = transform.position;
            p.x = (arena.MinX + arena.MaxX) / 2f;
            p.y = arena.GroundY - 2f + cam.orthographicSize;

            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.unscaledDeltaTime;
                float k = shakeStrength * (shakeTimer / shakeDuration);
                p.x += (Random.value * 2f - 1f) * k;
                p.y += (Random.value * 2f - 1f) * k;
            }
            transform.position = p;
        }
    }
}
