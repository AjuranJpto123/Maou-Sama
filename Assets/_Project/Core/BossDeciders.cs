using System;

namespace MaouSama.Core
{
    /// <summary>Ce qui choisit les actions du Roi Démon. Appelé à chaque image.</summary>
    public interface IBossDecider
    {
        BossAction Decide(CombatSim sim, float dt);
    }

    /// <summary>
    /// Base commune : le Roi Démon ne réfléchit pas à chaque image. Quand il est libre, il garde sa décision
    /// de déplacement un court instant ("temps de réaction"), puis choisit à nouveau.
    /// Une attaque est lancée immédiatement.
    /// </summary>
    public abstract class BossDeciderBase : IBossDecider
    {
        protected readonly Random Random;
        private readonly float reactionTime;
        private float timer;
        private BossAction current = BossAction.Idle;

        /// <summary>La dernière action choisie (affichage, statistiques).</summary>
        public BossAction LastChoice => current;

        protected BossDeciderBase(int seed, float reactionTime)
        {
            Random = new Random(seed);
            this.reactionTime = reactionTime;
        }

        public BossAction Decide(CombatSim sim, float dt)
        {
            timer -= dt;
            if (!sim.Boss.CanAct) return BossAction.Idle;

            bool isMovement = current == BossAction.Approach || current == BossAction.Retreat || current == BossAction.Idle;
            if (timer > 0f && isMovement) return current;

            current = Choose(sim);
            timer = reactionTime;
            return current;
        }

        protected abstract BossAction Choose(CombatSim sim);

        protected static bool InStrikeRange(CombatSim sim) => sim.Gap <= sim.Settings.boss.strike.range - 0.1f;
    }

    // =====================================================================
    //  Phase U2b : le Roi Démon à règles fixes
    // =====================================================================

    /// <summary>
    /// Un Roi Démon "classique" : il choisit au hasard parmi les actions qui ont du sens selon la distance.
    /// Il ne connaît pas le joueur : c'est la référence à battre pour le Roi Démon qui apprend.
    /// </summary>
    public sealed class RuleBasedBoss : BossDeciderBase
    {
        public RuleBasedBoss(int seed, float reactionTime = 0.25f) : base(seed, reactionTime)
        {
        }

        protected override BossAction Choose(CombatSim sim)
        {
            Fighter boss = sim.Boss;
            double roll = Random.NextDouble();

            if (InStrikeRange(sim))
            {
                if (boss.StrikeCooldown.IsReady && roll < 0.5) return BossAction.Strike;
                if (boss.ParryCooldown.IsReady && roll < 0.75) return BossAction.Parry;
                return roll < 0.9 ? BossAction.Idle : BossAction.Retreat;
            }

            if (sim.Gap > 4f)
            {
                if (boss.SpellCooldown.IsReady && roll < 0.5) return BossAction.Spell;
                return BossAction.Approach;
            }

            if (boss.SpellCooldown.IsReady && roll < 0.25) return BossAction.Spell;
            return roll < 0.85 ? BossAction.Approach : BossAction.Idle;
        }
    }

    // =====================================================================
    //  Phase U5 : le Roi Démon qui prédit le joueur (BossBrain)
    // =====================================================================

    /// <summary>
    /// Le Roi Démon adaptatif. À chaque décision :
    ///   1. son cerveau (PlayerModel) prédit la prochaine action du joueur : 6 probabilités ;
    ///   2. pour chacune de ses propres actions, il calcule un "intérêt" = somme des gains attendus
    ///      face à chaque action possible du joueur, pondérés par ces probabilités
    ///      (ex. parer est excellent si le joueur va frapper, inutile s'il va lancer un sort) ;
    ///   3. il choisit, avec un peu de hasard (pour rester humain et ne pas être prévisible).
    /// Plus le cerveau connaît le joueur, plus ses prédictions sont justes, plus ses choix sont bons.
    /// </summary>
    public sealed class AdaptiveBoss : BossDeciderBase
    {
        private readonly double temperature;

        public PlayerModel Model { get; set; }

        /// <summary>
        /// "Clairvoyance", de 0 à 1 : à quel point le Roi Démon se fie à ses prédictions.
        /// 0 = il ne sait rien du joueur (prédiction uniforme), 1 = il exploite pleinement son cerveau.
        /// Le jeu l'augmente à chaque cycle : c'est la courbe de progression du boss.
        /// </summary>
        public double Insight { get; set; } = 1.0;

        /// <summary>La clairvoyance conseillée pour un cycle donné (1, 2, 3…).</summary>
        public static double InsightForCycle(int cycle) => Math.Min(1.0, 0.2 + 0.16 * (cycle - 1));

        /// <summary>La dernière prédiction (pour l'affichage : "le Roi Démon pense que vous allez…").</summary>
        public double[] LastPrediction { get; private set; } = new double[ActionCounts.Hero];

        /// <summary>Les derniers intérêts calculés pour chaque action du boss (affichage, réglages).</summary>
        public double[] LastScores { get; } = new double[ActionCounts.Boss];

        public AdaptiveBoss(PlayerModel model, int seed, float reactionTime = 0.2f, double temperature = 0.15)
            : base(seed, reactionTime)
        {
            Model = model;
            this.temperature = temperature;
        }

        protected override BossAction Choose(CombatSim sim)
        {
            double[] p = Model != null ? Model.Predict(sim) : Uniform();
            LastPrediction = p;

            // La clairvoyance mélange la prédiction avec "je ne sais pas" (uniforme).
            if (Insight < 1.0)
            {
                var blended = new double[p.Length];
                for (int k = 0; k < p.Length; k++) blended[k] = Insight * p[k] + (1 - Insight) / p.Length;
                p = blended;
            }
            Score(sim, p, LastScores);

            // Peu clairvoyant, il hésite aussi davantage : ses choix sont plus hasardeux.
            double effectiveTemperature = temperature + 0.6 * (1.0 - Insight);
            return Pick(LastScores, effectiveTemperature);
        }

        /// <summary>
        /// Les "intérêts" de chaque action du Roi Démon face à la prédiction p.
        /// Public et statique pour pouvoir le tester et le régler à part.
        /// </summary>
        public static void Score(CombatSim sim, double[] p, double[] scores)
        {
            Fighter hero = sim.Hero, boss = sim.Boss;
            float gap = sim.Gap;
            bool inRange = InStrikeRange(sim);

            double pIdle = p[(int)HeroAction.Idle];
            double pStrike = p[(int)HeroAction.Strike];
            double pDash = p[(int)HeroAction.Dash];
            double pSpell = p[(int)HeroAction.Spell];
            double pToward = Observation.IsMoveToward(sim, HeroAction.MoveLeft) ? p[(int)HeroAction.MoveLeft] : p[(int)HeroAction.MoveRight];
            double pAway = p[(int)HeroAction.MoveLeft] + p[(int)HeroAction.MoveRight] - pToward;

            bool heroStrikeThreat = gap <= sim.Settings.hero.strike.range + 0.3f;
            bool heroDashThreat = gap <= sim.Settings.hero.dash.range + 0.3f;
            const double Unavailable = -10;

            scores[(int)BossAction.Idle] = 0.05;

            // Parer : excellent contre un coup ou un dash qui va arriver, du gâchis sinon.
            scores[(int)BossAction.Parry] = boss.ParryCooldown.IsReady
                ? 3.0 * pStrike * (heroStrikeThreat ? 1 : 0.2) + 3.0 * pDash * (heroDashThreat ? 1 : 0)
                  - 1.0 * pSpell - 0.6 * (pIdle + pToward + pAway)
                : Unavailable;

            // Frapper : punit un joueur qui incante, attend ou s'approche ; perd l'échange contre un coup (plus rapide) ou un dash (invincible).
            scores[(int)BossAction.Strike] = boss.StrikeCooldown.IsReady && inRange
                ? 2.0 * pSpell + 1.4 * pIdle + 1.0 * pToward + 0.2 * pAway - 1.2 * pStrike - 1.0 * pDash
                : Unavailable;

            // Lancer un sort : bon contre un joueur immobile ou qui fuit, inutile contre un dash (invincible).
            scores[(int)BossAction.Spell] = boss.SpellCooldown.IsReady
                ? 1.0 * pIdle + 0.9 * pAway + 0.6 * pSpell + (gap > 3f ? 0.6 * pToward : 0) - 1.3 * pDash
                  - (inRange ? 0.9 * pStrike : 0)
                : Unavailable;

            // S'approcher : pour aller frapper, surtout si le joueur fuit ou incante de loin.
            scores[(int)BossAction.Approach] = inRange
                ? -0.4
                : 0.35 + 0.6 * pAway + (gap > 2f ? 0.7 * pSpell : 0) + (boss.StrikeCooldown.IsReady ? 0.3 : 0);

            // Reculer : sortir de portée d'un joueur qui va frapper, quand on ne peut pas parer.
            scores[(int)BossAction.Retreat] = heroStrikeThreat
                ? 0.8 * pStrike - 0.2 + (boss.ParryCooldown.IsReady ? -0.5 : 0)
                : -0.5;

            if (hero.IsDead) for (int k = 0; k < scores.Length; k++) scores[k] = 0;
        }

        /// <summary>Choix "softmax" : l'action la plus intéressante a le plus de chances, sans être systématique.</summary>
        private BossAction Pick(double[] scores, double temperature)
        {
            double max = double.MinValue;
            foreach (double s in scores) max = Math.Max(max, s);

            var weights = new double[scores.Length];
            double total = 0;
            for (int k = 0; k < scores.Length; k++)
            {
                weights[k] = scores[k] <= -9 ? 0 : Math.Exp((scores[k] - max) / temperature);
                total += weights[k];
            }

            double roll = Random.NextDouble() * total;
            for (int k = 0; k < weights.Length; k++)
            {
                roll -= weights[k];
                if (roll <= 0) return (BossAction)k;
            }
            return BossAction.Idle;
        }

        private static double[] Uniform()
        {
            var p = new double[ActionCounts.Hero];
            for (int k = 0; k < p.Length; k++) p[k] = 1.0 / p.Length;
            return p;
        }
    }
}
