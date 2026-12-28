using UnityEngine;

namespace MaouSama.Combat
{
    /// <summary>
    /// L'apparence d'un personnage (des formes simples pour l'instant) :
    /// couleur de base, teinte selon ce qu'il fait, flash quand il est touché,
    /// transparence quand il est invincible, et un petit repère qui indique où il regarde.
    /// </summary>
    public sealed class CharacterVisual : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Transform facingMarker;
        [SerializeField] private Color baseColor = Color.white;

        private Color? tint;
        private float flashTimer;
        private Color flashColor = Color.white;
        private float alpha = 1f;
        private Vector3 baseScale;
        private float squashTimer;

        public SpriteRenderer Body => body;
        public Color BaseColor => baseColor;

        private void Awake()
        {
            if (body != null) baseScale = body.transform.localScale;
        }

        /// <summary>Teinte tant qu'elle est active (préparation d'une attaque, parade…). null = couleur normale.</summary>
        public void SetTint(Color? color) => tint = color;

        public void Flash(Color color, float duration)
        {
            flashColor = color;
            flashTimer = duration;
            squashTimer = 0.12f;
        }

        public void SetAlpha(float value) => alpha = Mathf.Clamp01(value);

        /// <summary>+1 = regarde à droite, -1 = à gauche.</summary>
        public void SetFacing(float facing)
        {
            if (facingMarker == null) return;
            Vector3 p = facingMarker.localPosition;
            p.x = Mathf.Abs(p.x) * (facing < 0 ? -1f : 1f);
            facingMarker.localPosition = p;
        }

        private void LateUpdate()
        {
            if (body == null) return;
            Color c = tint ?? baseColor;
            if (flashTimer > 0f)
            {
                flashTimer -= Time.unscaledDeltaTime;
                c = flashColor;
            }
            c.a = alpha;
            body.color = c;

            // Petit "écrasement" quand il est touché : le coup se sent.
            if (squashTimer > 0f)
            {
                squashTimer -= Time.unscaledDeltaTime;
                float k = squashTimer / 0.12f;
                body.transform.localScale = new Vector3(baseScale.x * (1f + 0.12f * k), baseScale.y * (1f - 0.08f * k), 1f);
            }
            else if (baseScale != Vector3.zero)
            {
                body.transform.localScale = baseScale;
            }
        }
    }
}
