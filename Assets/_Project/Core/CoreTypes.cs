using System;

namespace MaouSama.Core
{
    // =====================================================================
    //  Le cœur du jeu, SANS Unity : ce dossier ne dépend que de C# (et de NeuralNet).
    //  Le même code tourne dans Unity (affichage, commandes) et en .NET (tests, simulations,
    //  entraînement du cerveau du boss). Règle : jamais de "using UnityEngine" ici.
    // =====================================================================

    /// <summary>Ce que le héros peut faire. C'est aussi ce que le Roi Démon apprend à prédire.</summary>
    public enum HeroAction
    {
        Idle = 0,
        MoveLeft = 1,
        MoveRight = 2,
        Strike = 3,  // coup
        Dash = 4,    // attaque dashée (invincible pendant le dash)
        Spell = 5,   // sort à distance (imparable)
    }

    /// <summary>Ce que le Roi Démon peut faire.</summary>
    public enum BossAction
    {
        Idle = 0,
        Approach = 1,
        Retreat = 2,
        Strike = 3,  // coup au corps à corps
        Spell = 4,   // sort (projectile)
        Parry = 5,   // parade : bloque coup et dash, pas les sorts
    }

    public static class ActionCounts
    {
        public const int Hero = 6;
        public const int Boss = 6;
    }

    public enum Side
    {
        Hero,
        Boss,
    }

    /// <summary>Où en est un personnage.</summary>
    public enum Phase
    {
        Free,      // peut agir
        Windup,    // préparation (visible)
        Active,    // l'attaque touche / le dash avance / la parade est levée
        Recovery,  // temps mort après l'action
        Stunned,   // étourdi (coup paré)
        Dead,
    }

    public enum AttackKind
    {
        Strike,
        Dash,
        Spell,
    }

    /// <summary>Un ordre donné au héros pour cette image (par le joueur ou par un bot).</summary>
    public struct HeroCommand
    {
        public HeroAction Action;

        /// <summary>Pour le dash : -1 gauche, +1 droite, 0 = vers le Roi Démon.</summary>
        public int Direction;

        public HeroCommand(HeroAction action, int direction = 0)
        {
            Action = action;
            Direction = direction;
        }
    }

    // =====================================================================
    //  Temps de recharge et points de vie
    // =====================================================================

    public sealed class Cooldown
    {
        public float Duration { get; set; }
        public float Remaining { get; private set; }
        public bool IsReady => Remaining <= 0f;

        /// <summary>0 juste après utilisation, 1 quand c'est prêt.</summary>
        public float Progress01 => Duration <= 0f ? 1f : 1f - Remaining / Duration;

        public Cooldown(float duration) => Duration = Math.Max(0f, duration);

        public bool TryUse()
        {
            if (!IsReady) return false;
            Remaining = Duration;
            return true;
        }

        public void Tick(float dt)
        {
            if (Remaining > 0f) Remaining = Math.Max(0f, Remaining - dt);
        }

        public void Reset() => Remaining = 0f;
    }

    public sealed class HealthPool
    {
        public int Max { get; }
        public int Current { get; private set; }
        public bool IsDead => Current <= 0;
        public float Fraction => (float)Current / Max;

        public HealthPool(int max)
        {
            Max = Math.Max(1, max);
            Current = Max;
        }

        public int TakeDamage(int amount)
        {
            if (amount <= 0 || IsDead) return 0;
            int applied = Math.Min(amount, Current);
            Current -= applied;
            return applied;
        }

        public void Restore() => Current = Max;
    }

    // =====================================================================
    //  Réglages (modifiables dans l'Inspector Unity : classes [Serializable] à champs publics)
    // =====================================================================

    [Serializable]
    public sealed class AttackSettings
    {
        public int damage;
        public float cooldown;
        public float windup;
        public float active;
        public float recovery;

        /// <summary>Portée vers l'avant depuis le bord du corps (coup) ; distance parcourue (dash).</summary>
        public float range;

        public AttackSettings()
        {
        }

        public AttackSettings(int damage, float cooldown, float windup, float active, float recovery, float range)
        {
            this.damage = damage;
            this.cooldown = cooldown;
            this.windup = windup;
            this.active = active;
            this.recovery = recovery;
            this.range = range;
        }
    }

    [Serializable]
    public sealed class ProjectileSettings
    {
        public float speed;
        public float halfSize;
        public float lifetime;

        public ProjectileSettings()
        {
        }

        public ProjectileSettings(float speed, float halfSize, float lifetime)
        {
            this.speed = speed;
            this.halfSize = halfSize;
            this.lifetime = lifetime;
        }
    }

    [Serializable]
    public sealed class HeroSettings
    {
        public int maxHealth = 150;
        public float moveSpeed = 5f;
        public float halfWidth = 0.4f;
        public AttackSettings strike = new AttackSettings(10, 0.5f, 0.08f, 0.12f, 0.15f, 1.1f);
        public AttackSettings dash = new AttackSettings(15, 3f, 0f, 0.25f, 0.12f, 4f);
        public AttackSettings spell = new AttackSettings(12, 4f, 0.3f, 0f, 0.15f, 0f);
        public ProjectileSettings spellProjectile = new ProjectileSettings(12f, 0.25f, 2f);
    }

    [Serializable]
    public sealed class BossSettings
    {
        public int maxHealth = 280;
        public float moveSpeed = 2.5f;
        public float halfWidth = 0.8f;
        public AttackSettings strike = new AttackSettings(20, 1.7f, 0.6f, 0.15f, 0.5f, 1.6f);
        public AttackSettings spell = new AttackSettings(12, 3.5f, 0.8f, 0f, 0.4f, 0f);
        public ProjectileSettings spellProjectile = new ProjectileSettings(9f, 0.35f, 3f);

        /// <summary>Parade : "active" = durée pendant laquelle elle bloque.</summary>
        public AttackSettings parry = new AttackSettings(0, 4f, 0f, 0.4f, 0.3f, 0f);

        /// <summary>Durée d'étourdissement du héros quand son coup ou son dash est paré.</summary>
        public float parryStun = 0.6f;
    }

    [Serializable]
    public sealed class ArenaSettings
    {
        public float minX = -9f;
        public float maxX = 9f;
        public float heroStartX = -5f;
        public float bossStartX = 5f;

        /// <summary>Un combat qui dure plus longtemps est déclaré nul (sécurité pour les simulations).</summary>
        public float timeLimit = 180f;

        public float Width => maxX - minX;
        public float Center => (minX + maxX) / 2f;
    }

    [Serializable]
    public sealed class CombatSettings
    {
        public HeroSettings hero = new HeroSettings();
        public BossSettings boss = new BossSettings();
        public ArenaSettings arena = new ArenaSettings();
    }
}
