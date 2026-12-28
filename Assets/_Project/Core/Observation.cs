using System;

namespace MaouSama.Core
{
    /// <summary>
    /// Ce que "voit" le cerveau du Roi Démon : la situation du combat traduite en nombres (entre -1 et 1),
    /// exactement comme les 784 pixels pour les formes.
    /// </summary>
    public static class Observation
    {
        public const int Size = 27;

        public static double[] Build(CombatSim sim)
        {
            var features = new double[Size];
            Build(sim, features);
            return features;
        }

        public static void Build(CombatSim sim, double[] f)
        {
            Fighter hero = sim.Hero, boss = sim.Boss;
            ArenaSettings arena = sim.Settings.arena;
            BossSettings bs = sim.Settings.boss;
            float halfWidth = arena.Width / 2f;
            float side = Math.Sign(hero.X - boss.X); // -1 : le héros est à gauche du boss

            int i = 0;
            // --- Positions ---
            f[i++] = Clamp(sim.Gap / 10f);                                  // 0  écart entre les corps
            f[i++] = side;                                                   // 1  de quel côté est le héros
            f[i++] = (hero.X - arena.Center) / halfWidth;                    // 2
            f[i++] = (boss.X - arena.Center) / halfWidth;                    // 3
            float wallBehind = side < 0 ? hero.Left - arena.minX : arena.maxX - hero.Right;
            f[i++] = Clamp(wallBehind / arena.Width);                        // 4  place pour reculer

            // --- Points de vie ---
            f[i++] = hero.Health.Fraction;                                   // 5
            f[i++] = boss.Health.Fraction;                                   // 6

            // --- Recharges du héros (0 = prêt, 1 = vient d'être utilisé) ---
            f[i++] = 1.0 - hero.StrikeCooldown.Progress01;                   // 7
            f[i++] = 1.0 - hero.DashCooldown.Progress01;                     // 8
            f[i++] = 1.0 - hero.SpellCooldown.Progress01;                    // 9

            // --- Ce que fait le Roi Démon (un seul 1 parmi 5) ---
            var bossAction = (BossAction)boss.Action;
            bool busy = boss.Phase != Phase.Free && !boss.IsDead;
            f[i++] = busy ? 0 : 1;                                                                    // 10 libre
            f[i++] = busy && bossAction == BossAction.Strike && boss.Phase != Phase.Recovery ? 1 : 0; // 11 coup qui arrive
            f[i++] = busy && bossAction == BossAction.Spell && boss.Phase != Phase.Recovery ? 1 : 0;  // 12 sort qui arrive
            f[i++] = boss.ParryActive ? 1 : 0;                                                        // 13 parade levée
            f[i++] = busy && boss.Phase == Phase.Recovery ? 1 : 0;                                    // 14 vulnérable
            f[i++] = Clamp(boss.PhaseTime);                                                           // 15

            // --- Recharges du Roi Démon ---
            f[i++] = boss.StrikeCooldown.IsReady ? 1 : 0;                    // 16
            f[i++] = boss.SpellCooldown.IsReady ? 1 : 0;                     // 17
            f[i++] = boss.ParryCooldown.IsReady ? 1 : 0;                     // 18

            // --- Danger ---
            f[i++] = IncomingProjectile(sim);                                 // 19 un sort arrive (1 = tout près)
            f[i++] = sim.Gap <= bs.strike.range ? 1 : 0;                      // 20 à portée du coup du boss

            // --- Dernière action du héros (un seul 1 parmi 6) ---
            for (int a = 0; a < ActionCounts.Hero; a++) f[i++] = hero.Action == a ? 1 : 0; // 21-26
        }

        private static double IncomingProjectile(CombatSim sim)
        {
            double best = 0;
            foreach (ProjectileState p in sim.Projectiles)
            {
                if (p.Owner != Side.Boss || p.PassedTarget) continue;
                float toward = Math.Sign(sim.Hero.X - p.X);
                if (toward != p.Direction) continue;
                float distance = Math.Abs(sim.Hero.X - p.X);
                best = Math.Max(best, 1.0 - Math.Min(distance / 10f, 1f));
            }
            return best;
        }

        private static double Clamp(double v) => Math.Max(-1.0, Math.Min(1.0, v));

        /// <summary>
        /// Convertit une action gauche/droite en "vers le boss" / "loin du boss", plus parlant pour décider.
        /// </summary>
        public static bool IsMoveToward(CombatSim sim, HeroAction action)
        {
            float towardBoss = Math.Sign(sim.Boss.X - sim.Hero.X);
            return action == HeroAction.MoveRight && towardBoss > 0 || action == HeroAction.MoveLeft && towardBoss < 0;
        }
    }
}
