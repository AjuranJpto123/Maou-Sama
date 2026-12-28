using System;

namespace MaouSama.Core
{
    /// <summary>Ce qui pilote le héros : le joueur (dans Unity) ou un bot (simulations, démo).</summary>
    public interface IHeroPilot
    {
        HeroCommand Decide(CombatSim sim, float dt);
    }

    /// <summary>
    /// Le "style" d'un joueur simulé. Chaque profil a ses habitudes : c'est ce que le Roi Démon doit découvrir.
    /// </summary>
    [Serializable]
    public sealed class BotProfile
    {
        public string name = "Bot";

        /// <summary>Distance (entre les corps) à laquelle il aime se tenir.</summary>
        public float preferredGap = 0.3f;

        /// <summary>Probabilité de frapper quand le boss est à portée et que le coup est prêt.</summary>
        public double strikeRate = 0.7;

        /// <summary>Probabilité de foncer (dash) quand c'est possible et utile.</summary>
        public double dashRate = 0.3;

        /// <summary>Probabilité de lancer un sort quand il est prêt.</summary>
        public double spellRate = 0.3;

        /// <summary>Probabilité de réagir à une attaque du boss qui se prépare (esquive).</summary>
        public double dodgeSkill = 0.5;

        /// <summary>Esquive en traversant le boss (dash) plutôt qu'en s'éloignant.</summary>
        public double dashThroughRate = 0.5;

        /// <summary>Profite des temps morts du boss pour frapper.</summary>
        public double punishRate = 0.5;

        /// <summary>Part d'actions au hasard (un humain n'est jamais parfait).</summary>
        public double noise = 0.08;

        /// <summary>Temps de réaction, en secondes.</summary>
        public float reactionTime = 0.2f;

        public BotProfile Copy() => (BotProfile)MemberwiseClone();

        // ------------------------------------------------------------------
        //  Les profils types
        // ------------------------------------------------------------------
        public static BotProfile Bourrin => new BotProfile
        {
            name = "Bourrin", preferredGap = 0.2f, strikeRate = 0.95, dashRate = 0.5, spellRate = 0.1,
            dodgeSkill = 0.2, dashThroughRate = 0.8, punishRate = 0.3, noise = 0.05, reactionTime = 0.18f,
        };

        public static BotProfile Mage => new BotProfile
        {
            name = "Mage", preferredGap = 4.5f, strikeRate = 0.5, dashRate = 0.25, spellRate = 0.95,
            dodgeSkill = 0.65, dashThroughRate = 0.15, punishRate = 0.5, noise = 0.06, reactionTime = 0.22f,
        };

        public static BotProfile Dasheur => new BotProfile
        {
            name = "Dasheur", preferredGap = 2.5f, strikeRate = 0.6, dashRate = 0.95, spellRate = 0.2,
            dodgeSkill = 0.5, dashThroughRate = 0.9, punishRate = 0.4, noise = 0.06, reactionTime = 0.2f,
        };

        public static BotProfile Prudent => new BotProfile
        {
            name = "Prudent", preferredGap = 2f, strikeRate = 0.4, dashRate = 0.2, spellRate = 0.5,
            dodgeSkill = 0.85, dashThroughRate = 0.3, punishRate = 0.9, noise = 0.05, reactionTime = 0.2f,
        };

        public static BotProfile Equilibre => new BotProfile
        {
            name = "Équilibré", preferredGap = 1f, strikeRate = 0.65, dashRate = 0.35, spellRate = 0.45,
            dodgeSkill = 0.55, dashThroughRate = 0.5, punishRate = 0.6, noise = 0.08, reactionTime = 0.2f,
        };

        public static BotProfile[] All => new[] { Bourrin, Mage, Dasheur, Prudent, Equilibre };
    }

    /// <summary>
    /// Un joueur simulé, piloté par un BotProfile. Il "réfléchit" toutes les reactionTime secondes
    /// et garde sa décision de déplacement entre deux réflexions, comme un humain qui tient une touche.
    /// </summary>
    public sealed class StyleBot : IHeroPilot
    {
        private readonly BotProfile profile;
        private readonly Random random;
        private float timer;
        private HeroCommand held = new HeroCommand(HeroAction.Idle);

        public BotProfile Profile => profile;

        public StyleBot(BotProfile profile, int seed)
        {
            this.profile = profile;
            random = new Random(seed);
        }

        public HeroCommand Decide(CombatSim sim, float dt)
        {
            timer -= dt;
            if (timer > 0f) return Hold(held);

            timer = profile.reactionTime * (float)(0.75 + 0.5 * random.NextDouble());
            held = Think(sim);
            return held;
        }

        /// <summary>On garde un déplacement, mais on ne "répète" pas une attaque déjà lancée.</summary>
        private static HeroCommand Hold(HeroCommand command)
        {
            bool isMove = command.Action == HeroAction.MoveLeft || command.Action == HeroAction.MoveRight;
            return isMove ? command : new HeroCommand(HeroAction.Idle);
        }

        private HeroCommand Think(CombatSim sim)
        {
            Fighter hero = sim.Hero, boss = sim.Boss;
            if (!hero.CanAct) return new HeroCommand(HeroAction.Idle);

            float gap = sim.Gap;
            float towardBoss = Math.Sign(boss.X - hero.X);
            HeroSettings hs = sim.Settings.hero;
            BossSettings bs = sim.Settings.boss;

            if (random.NextDouble() < profile.noise) return RandomAction(towardBoss);

            // 1. Danger : le boss prépare un coup et on est à portée, ou un sort arrive.
            bool strikeIncoming = boss.Phase == Phase.Windup && boss.Action == (int)BossAction.Strike && gap <= bs.strike.range + 0.6f;
            bool spellIncoming = Observation.Build(sim)[19] > 0.55;
            if ((strikeIncoming || spellIncoming) && random.NextDouble() < profile.dodgeSkill)
            {
                if (hero.DashCooldown.IsReady && random.NextDouble() < profile.dashThroughRate)
                    return new HeroCommand(HeroAction.Dash, (int)towardBoss);   // à travers (invincible)
                if (hero.DashCooldown.IsReady && strikeIncoming)
                    return new HeroCommand(HeroAction.Dash, -(int)towardBoss);  // dash pour fuir
                return Move(-towardBoss);
            }

            // 2. Le boss est dans un temps mort : on punit.
            bool bossVulnerable = boss.Phase == Phase.Recovery;
            if (bossVulnerable && random.NextDouble() < profile.punishRate)
            {
                if (gap <= hs.strike.range && hero.StrikeCooldown.IsReady) return new HeroCommand(HeroAction.Strike);
                if (gap <= hs.dash.range && hero.DashCooldown.IsReady) return new HeroCommand(HeroAction.Dash, (int)towardBoss);
                if (hero.SpellCooldown.IsReady) return new HeroCommand(HeroAction.Spell);
                return Move(towardBoss);
            }

            // 3. Les habitudes d'attaque.
            if (gap <= hs.strike.range && hero.StrikeCooldown.IsReady && random.NextDouble() < profile.strikeRate)
                return new HeroCommand(HeroAction.Strike);
            if (hero.SpellCooldown.IsReady && gap > 1.5f && random.NextDouble() < profile.spellRate)
                return new HeroCommand(HeroAction.Spell);
            if (hero.DashCooldown.IsReady && gap > 0.5f && gap <= hs.dash.range && random.NextDouble() < profile.dashRate)
                return new HeroCommand(HeroAction.Dash, (int)towardBoss);

            // 4. Se placer à sa distance préférée.
            if (gap > profile.preferredGap + 0.4f) return Move(towardBoss);
            if (gap < profile.preferredGap - 0.4f)
            {
                float wallBehind = towardBoss > 0 ? hero.Left - sim.Settings.arena.minX : sim.Settings.arena.maxX - hero.Right;
                if (wallBehind > 0.5f) return Move(-towardBoss);
            }
            return new HeroCommand(HeroAction.Idle);
        }

        private static HeroCommand Move(float direction) =>
            new HeroCommand(direction < 0 ? HeroAction.MoveLeft : HeroAction.MoveRight);

        private HeroCommand RandomAction(float towardBoss)
        {
            var action = (HeroAction)random.Next(ActionCounts.Hero);
            return new HeroCommand(action, action == HeroAction.Dash ? (int)towardBoss : 0);
        }
    }

    /// <summary>
    /// Un joueur aux habitudes étranges, qui ne ressemble à aucun des styles "classiques" :
    ///   - quand le boss est vulnérable, il lance un sort au lieu de frapper ;
    ///   - dès que le boss est proche, il s'enfuit d'un dash (ou en reculant) ;
    ///   - de loin, il charge d'un dash ;
    ///   - à mi-distance, il attend, puis frappe dans le vide en avançant.
    /// Sert à vérifier que le Roi Démon apprend VRAIMENT un joueur qu'il n'a jamais vu.
    /// </summary>
    public sealed class HabitBot : IHeroPilot
    {
        private readonly Random random;
        private readonly float reactionTime;
        private float timer;
        private HeroCommand held = new HeroCommand(HeroAction.Idle);

        public HabitBot(int seed, float reactionTime = 0.2f)
        {
            random = new Random(seed);
            this.reactionTime = reactionTime;
        }

        public HeroCommand Decide(CombatSim sim, float dt)
        {
            timer -= dt;
            if (timer > 0f)
            {
                bool isMove = held.Action == HeroAction.MoveLeft || held.Action == HeroAction.MoveRight;
                return isMove ? held : new HeroCommand(HeroAction.Idle);
            }
            timer = reactionTime * (float)(0.75 + 0.5 * random.NextDouble());
            held = Think(sim);
            return held;
        }

        private HeroCommand Think(CombatSim sim)
        {
            Fighter hero = sim.Hero, boss = sim.Boss;
            if (!hero.CanAct) return new HeroCommand(HeroAction.Idle);
            float gap = sim.Gap;
            float toward = Math.Sign(boss.X - hero.X);
            HeroCommand away = new HeroCommand(toward > 0 ? HeroAction.MoveLeft : HeroAction.MoveRight);
            HeroCommand closer = new HeroCommand(toward > 0 ? HeroAction.MoveRight : HeroAction.MoveLeft);

            if (random.NextDouble() < 0.05) return new HeroCommand((HeroAction)random.Next(ActionCounts.Hero), (int)toward);
            HeroSettings hs = sim.Settings.hero;

            // Habitude 1 : face à un coup qui se prépare, il fuit TOUJOURS d'un dash vers l'arrière (jamais à travers).
            bool strikeIncoming = boss.Phase == Phase.Windup && boss.Action == (int)BossAction.Strike && gap <= sim.Settings.boss.strike.range + 0.6f;
            if (strikeIncoming && random.NextDouble() < 0.9)
                return hero.DashCooldown.IsReady ? new HeroCommand(HeroAction.Dash, -(int)toward) : away;

            // Habitude 2 : il ne punit qu'au contact ; sinon il "punit" au sort.
            if (boss.Phase == Phase.Recovery)
            {
                if (gap <= hs.strike.range && hero.StrikeCooldown.IsReady) return new HeroCommand(HeroAction.Strike);
                return hero.SpellCooldown.IsReady ? new HeroCommand(HeroAction.Spell) : closer;
            }

            // Habitude 3 : de loin, il charge d'un dash.
            if (gap > 4f)
                return hero.DashCooldown.IsReady && random.NextDouble() < 0.7 ? new HeroCommand(HeroAction.Dash, (int)toward) : closer;

            // Habitude 4 : à mi-distance, sort dès qu'il est prêt.
            if (gap > 1.5f)
                return hero.SpellCooldown.IsReady && random.NextDouble() < 0.8 ? new HeroCommand(HeroAction.Spell) : closer;

            // Au contact : frappe souvent, sinon recule un peu.
            if (hero.StrikeCooldown.IsReady && random.NextDouble() < 0.75) return new HeroCommand(HeroAction.Strike);
            return random.NextDouble() < 0.5 ? new HeroCommand(HeroAction.Idle) : away;
        }
    }
}
