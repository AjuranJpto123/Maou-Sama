using MaouSama.Core;

namespace MaouSama.Core.Tests;

/// <summary>Les règles du combat (phase U2), testées sans Unity.</summary>
public class CombatSimTests
{
    private const float Dt = CombatSim.FixedDeltaTime;
    private static readonly CombatSettings Defaults = new();
    private static int BossMax => Defaults.boss.maxHealth;
    private static int HeroMax => Defaults.hero.maxHealth;
    private static int HeroStrike => Defaults.hero.strike.damage;

    private static CombatSim NewSim(float heroX = -5f, float bossX = 5f)
    {
        var settings = new CombatSettings();
        settings.arena.heroStartX = heroX;
        settings.arena.bossStartX = bossX;
        return new CombatSim(settings);
    }

    private static void Run(CombatSim sim, float seconds, HeroAction hero, BossAction boss = BossAction.Idle, int direction = 0)
    {
        int steps = (int)Math.Round(seconds / Dt);
        for (int k = 0; k < steps; k++) sim.Step(Dt, new HeroCommand(hero, direction), boss);
    }

    /// <summary>Une seule image avec l'ordre, puis on attend sans rien faire.</summary>
    private static void Tap(CombatSim sim, HeroAction hero, float waitAfter, BossAction boss = BossAction.Idle, int direction = 0)
    {
        sim.Step(Dt, new HeroCommand(hero, direction), boss);
        Run(sim, waitAfter, HeroAction.Idle);
    }

    [Fact]
    public void Le_heros_marche_mais_ne_traverse_pas_le_roi_demon()
    {
        CombatSim sim = NewSim();
        Run(sim, 1f, HeroAction.MoveRight);
        Assert.Equal(0f, sim.Hero.X, 1); // 5 unités/s pendant 1 s, depuis -5

        Run(sim, 5f, HeroAction.MoveRight);
        Assert.True(sim.Gap >= 0f, $"Le héros ne doit pas entrer dans le boss (écart {sim.Gap})");
        Assert.True(sim.Gap < 0.2f, "Il doit pouvoir venir au contact.");
    }

    [Fact]
    public void Le_coup_touche_a_portee_et_pas_de_loin()
    {
        CombatSim far = NewSim();
        Tap(far, HeroAction.Strike, 0.5f);
        Assert.Equal(BossMax, far.Boss.Health.Current);

        CombatSim near = NewSim(heroX: 3.5f);
        Tap(near, HeroAction.Strike, 0.5f);
        Assert.Equal(BossMax - HeroStrike, near.Boss.Health.Current);
    }

    [Fact]
    public void Le_temps_de_recharge_empeche_de_frapper_en_boucle()
    {
        CombatSim sim = NewSim(heroX: 3.5f);
        Run(sim, 0.45f, HeroAction.Strike); // on "spamme" pendant 0,45 s : un seul coup (recharge 0,5 s)
        Assert.Equal(BossMax - HeroStrike, sim.Boss.Health.Current);

        Run(sim, 0.6f, HeroAction.Strike);  // la recharge est passée : un second coup
        Assert.Equal(BossMax - 2 * HeroStrike, sim.Boss.Health.Current);
    }

    [Fact]
    public void Le_dash_traverse_le_roi_demon_le_touche_et_rend_invincible()
    {
        CombatSim sim = NewSim(heroX: 2.5f);
        sim.Step(Dt, new HeroCommand(HeroAction.Dash), BossAction.Idle);
        Assert.True(sim.Hero.Invulnerable);

        Run(sim, 0.5f, HeroAction.Idle);
        Assert.Equal(BossMax - Defaults.hero.dash.damage, sim.Boss.Health.Current);
        Assert.True(sim.Hero.X > sim.Boss.X, "Le héros doit ressortir de l'autre côté.");
        Assert.True(sim.Gap >= 0f, "Il ne doit pas rester coincé dans le boss.");
        Assert.False(sim.Hero.Invulnerable);
    }

    [Fact]
    public void La_parade_bloque_le_coup_et_etourdit_le_heros()
    {
        CombatSim sim = NewSim(heroX: 3.5f);
        sim.Step(Dt, new HeroCommand(HeroAction.Idle), BossAction.Parry);
        Assert.True(sim.Boss.ParryActive);

        Tap(sim, HeroAction.Strike, 0.15f);
        Assert.Equal(BossMax, sim.Boss.Health.Current);
        Assert.Equal(Phase.Stunned, sim.Hero.Phase);
        Assert.Equal(Phase.Free, sim.Boss.Phase); // libre de riposter
    }

    [Fact]
    public void La_parade_ne_bloque_pas_le_sort()
    {
        CombatSim sim = NewSim(heroX: 0f);
        Tap(sim, HeroAction.Spell, 0.32f);            // incantation 0,3 s, le sort part
        sim.Step(Dt, new HeroCommand(HeroAction.Idle), BossAction.Parry);
        Run(sim, 0.5f, HeroAction.Idle);
        Assert.Equal(BossMax - Defaults.hero.spell.damage, sim.Boss.Health.Current); // dégâts malgré la parade
    }

    [Fact]
    public void Le_coup_du_roi_demon_se_prepare_puis_touche()
    {
        CombatSim sim = NewSim(heroX: 3.5f);
        sim.Step(Dt, new HeroCommand(HeroAction.Idle), BossAction.Strike);
        Run(sim, 0.5f, HeroAction.Idle);
        Assert.Equal(HeroMax, sim.Hero.Health.Current);   // encore en préparation (0,6 s)

        Run(sim, 0.3f, HeroAction.Idle);
        Assert.Equal(HeroMax - Defaults.boss.strike.damage, sim.Hero.Health.Current);
    }

    [Fact]
    public void Un_dash_traverse_le_sort_du_roi_demon_sans_degats()
    {
        CombatSim sim = NewSim(heroX: -5f, bossX: 5f);
        sim.Step(Dt, new HeroCommand(HeroAction.Idle), BossAction.Spell);
        Run(sim, 0.85f, HeroAction.Idle);                      // le sort part (préparation 0,8 s)
        ProjectileState spell = Assert.Single(sim.Projectiles);

        // On attend qu'il soit tout près, puis on fonce à travers.
        while (spell.X - sim.Hero.Right > 0.6f) sim.Step(Dt, new HeroCommand(HeroAction.Idle), BossAction.Idle);
        Tap(sim, HeroAction.Dash, 0.6f);
        Assert.Equal(HeroMax, sim.Hero.Health.Current);
    }

    [Fact]
    public void Le_combat_se_termine_quand_le_roi_demon_tombe()
    {
        var settings = new CombatSettings();
        settings.boss.maxHealth = 20;
        settings.arena.heroStartX = 3.5f;
        var sim = new CombatSim(settings);

        Run(sim, 1.2f, HeroAction.Strike);
        Assert.True(sim.IsOver);
        Assert.Equal(Side.Hero, sim.Winner);
        Assert.Equal(Phase.Dead, sim.Boss.Phase);
    }

    [Fact]
    public void La_simulation_est_deterministe()
    {
        FightResult a = FightRunner.Run(new CombatSettings(), new StyleBot(BotProfile.Equilibre, 3), new RuleBasedBoss(4));
        FightResult b = FightRunner.Run(new CombatSettings(), new StyleBot(BotProfile.Equilibre, 3), new RuleBasedBoss(4));
        Assert.Equal(a.Winner, b.Winner);
        Assert.Equal(a.Duration, b.Duration);
        Assert.Equal(a.DamageToBoss, b.DamageToBoss);
    }

    [Theory]
    [InlineData("Bourrin")]
    [InlineData("Mage")]
    [InlineData("Dasheur")]
    [InlineData("Prudent")]
    [InlineData("Équilibré")]
    public void Chaque_style_de_bot_joue_un_vrai_combat(string name)
    {
        BotProfile profile = BotProfile.All.Single(p => p.name == name);
        FightResult r = FightRunner.Run(new CombatSettings(), new StyleBot(profile, 1), new RuleBasedBoss(1));

        Assert.True(r.Winner != null, "Le combat doit se terminer avant le temps limite.");
        Assert.True(r.DamageToBoss > 0 && r.DamageToHero > 0, "Les deux camps doivent se toucher.");
    }
}
