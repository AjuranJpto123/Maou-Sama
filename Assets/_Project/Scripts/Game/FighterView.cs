using MaouSama.Combat;
using MaouSama.Core;
using UnityEngine;

namespace MaouSama.Game
{
    /// <summary>
    /// Affiche un combattant de la simulation : position, orientation, et une teinte selon ce qu'il fait
    /// (préparation d'attaque, parade, étourdi, invincible, mort).
    /// </summary>
    [RequireComponent(typeof(CharacterVisual))]
    public sealed class FighterView : MonoBehaviour
    {
        private static readonly Color WindupStrike = new Color(1f, 0.75f, 0.3f);
        private static readonly Color WindupSpell = new Color(0.65f, 0.45f, 1f);
        private static readonly Color ParryColor = new Color(1f, 0.92f, 0.35f);
        private static readonly Color StunnedColor = new Color(0.55f, 0.55f, 0.6f);
        private static readonly Color DeadColor = new Color(0.18f, 0.16f, 0.2f);

        private CharacterVisual visual;
        private float groundY;

        public CharacterVisual Visual => visual != null ? visual : (visual = GetComponent<CharacterVisual>());

        private void Awake()
        {
            visual = GetComponent<CharacterVisual>();
            groundY = transform.position.y;
        }

        public void Sync(Fighter fighter, float x)
        {
            if (visual == null) Awake();
            transform.position = new Vector3(x, groundY, transform.position.z);
            visual.SetFacing(fighter.Facing);
            visual.SetAlpha(fighter.Invulnerable ? 0.4f : 1f);
            visual.SetTint(TintFor(fighter));
        }

        private static Color? TintFor(Fighter f)
        {
            if (f.IsDead) return DeadColor;
            if (f.Phase == Phase.Stunned) return StunnedColor;
            if (f.ParryActive) return ParryColor;
            if (f.Phase != Phase.Windup) return null;

            bool isSpell = f.Side == Side.Hero ? f.Action == (int)HeroAction.Spell : f.Action == (int)BossAction.Spell;
            // La préparation s'intensifie jusqu'au moment où le coup part : on la voit venir.
            return isSpell ? WindupSpell : WindupStrike;
        }
    }
}
