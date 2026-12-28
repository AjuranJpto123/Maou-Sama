namespace MaouSama.Core
{
    /// <summary>
    /// Phase U3 : enregistre ce que fait le joueur dans chaque situation.
    /// À appeler à chaque image AVANT sim.Step, avec l'ordre que le joueur vient de donner.
    ///
    /// On n'enregistre que quand le héros est libre d'agir :
    ///   - toujours quand il lance une attaque (c'est le plus précieux à prédire) ;
    ///   - sinon une fois tous les "interval" (sinon 60 exemples/s de "je marche à droite" noieraient le reste).
    /// Une attaque demandée alors qu'elle recharge encore compte comme "attendre" (c'est ce qui se passe vraiment).
    /// </summary>
    public sealed class ObservationRecorder
    {
        private readonly float interval;
        private float timer;

        public SampleSet Samples { get; }

        public ObservationRecorder(SampleSet target = null, float interval = 0.1f)
        {
            Samples = target ?? new SampleSet();
            this.interval = interval;
        }

        public void Record(CombatSim sim, HeroCommand command, float dt)
        {
            timer += dt;
            if (sim.IsOver || !sim.Hero.CanAct) return;

            HeroAction action = Effective(sim.Hero, command.Action);
            bool isAttack = action == HeroAction.Strike || action == HeroAction.Dash || action == HeroAction.Spell;
            if (!isAttack && timer < interval) return;

            timer = 0f;
            Samples.Add(Observation.Build(sim), (int)action);
        }

        public static HeroAction Effective(Fighter hero, HeroAction action)
        {
            switch (action)
            {
                case HeroAction.Strike: return hero.StrikeCooldown.IsReady ? action : HeroAction.Idle;
                case HeroAction.Dash: return hero.DashCooldown.IsReady ? action : HeroAction.Idle;
                case HeroAction.Spell: return hero.SpellCooldown.IsReady ? action : HeroAction.Idle;
                default: return action;
            }
        }
    }
}
