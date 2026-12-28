using System;

namespace MaouSama.Core
{
    /// <summary>Le bilan d'un combat.</summary>
    public sealed class FightResult
    {
        public Side? Winner;
        public float Duration;
        public int DamageToBoss;
        public int DamageToHero;
        public int HeroHealthLeft;
        public int BossHealthLeft;
        public int Parries;          // coups ou dashs du héros parés par le boss
        public int BossHits;         // coups du boss qui ont touché
        public int HeroDodges;       // coups esquivés par le héros (dash)
        public int[] HeroActions = new int[ActionCounts.Hero];
        public int[] BossActions = new int[ActionCounts.Boss];

        public bool BossWon => Winner == Side.Boss;
    }

    /// <summary>
    /// Fait se battre un pilote de héros et un décideur de boss jusqu'à la fin, sans Unity,
    /// à pas de temps fixe. Peut enregistrer les observations (pour entraîner le cerveau).
    /// </summary>
    public static class FightRunner
    {
        public static FightResult Run(CombatSettings settings, IHeroPilot pilot, IBossDecider boss,
                                      ObservationRecorder recorder = null)
        {
            var sim = new CombatSim(settings);
            return Run(sim, pilot, boss, recorder);
        }

        public static FightResult Run(CombatSim sim, IHeroPilot pilot, IBossDecider boss, ObservationRecorder recorder = null)
        {
            const float dt = CombatSim.FixedDeltaTime;
            var result = new FightResult();

            while (!sim.IsOver)
            {
                HeroCommand heroCommand = pilot.Decide(sim, dt);
                BossAction bossCommand = boss.Decide(sim, dt);
                recorder?.Record(sim, heroCommand, dt);
                sim.Step(dt, heroCommand, bossCommand);
                Accumulate(sim, result);
            }

            result.Winner = sim.Winner;
            result.Duration = sim.Time;
            result.HeroHealthLeft = sim.Hero.Health.Current;
            result.BossHealthLeft = sim.Boss.Health.Current;
            return result;
        }

        public static void Accumulate(CombatSim sim, FightResult result)
        {
            foreach (CombatEvent e in sim.Events)
            {
                switch (e.Type)
                {
                    case CombatEventType.Hit:
                        if (e.Side == Side.Boss) result.DamageToBoss += e.Damage;
                        else
                        {
                            result.DamageToHero += e.Damage;
                            result.BossHits++;
                        }
                        break;
                    case CombatEventType.Blocked:
                        result.Parries++;
                        break;
                    case CombatEventType.Dodged:
                        if (e.Side == Side.Hero) result.HeroDodges++;
                        break;
                    case CombatEventType.ActionStarted:
                        if (e.Side == Side.Hero) result.HeroActions[e.Action]++;
                        else result.BossActions[e.Action]++;
                        break;
                }
            }
        }
    }
}
