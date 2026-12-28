using MaouSama.Core;

namespace MaouSama.Core.Tests;

/// <summary>Le cerveau du Roi Démon (phases U3 à U5), testé sans Unity.</summary>
public class BossAiTests
{
    private static double[] Certain(HeroAction action)
    {
        var p = new double[ActionCounts.Hero];
        p[(int)action] = 1;
        return p;
    }

    private static BossAction Best(CombatSim sim, double[] prediction)
    {
        var scores = new double[ActionCounts.Boss];
        AdaptiveBoss.Score(sim, prediction, scores);
        return (BossAction)Array.IndexOf(scores, scores.Max());
    }

    private static CombatSim Close()
    {
        var settings = new CombatSettings();
        settings.arena.heroStartX = 3.6f; // au contact du boss (en x = 5)
        return new CombatSim(settings);
    }

    [Fact]
    public void S_il_prevoit_un_coup_au_contact_il_pare()
    {
        Assert.Equal(BossAction.Parry, Best(Close(), Certain(HeroAction.Strike)));
    }

    [Fact]
    public void S_il_prevoit_un_sort_au_contact_il_frappe()
    {
        Assert.Equal(BossAction.Strike, Best(Close(), Certain(HeroAction.Spell)));
    }

    [Fact]
    public void S_il_prevoit_un_dash_il_ne_lance_pas_de_sort()
    {
        var settings = new CombatSettings();
        settings.arena.heroStartX = 0f;
        Assert.NotEqual(BossAction.Spell, Best(new CombatSim(settings), Certain(HeroAction.Dash)));
    }

    [Fact]
    public void De_loin_face_a_un_joueur_qui_fuit_il_s_approche_ou_lance_un_sort()
    {
        BossAction best = Best(new CombatSim(new CombatSettings()), Certain(HeroAction.MoveLeft));
        Assert.Contains(best, new[] { BossAction.Approach, BossAction.Spell });
    }

    [Fact]
    public void L_enregistreur_garde_les_attaques_et_ignore_les_attaques_qui_rechargent()
    {
        var sim = new CombatSim(new CombatSettings());
        var recorder = new ObservationRecorder(interval: 1000f);

        recorder.Record(sim, new HeroCommand(HeroAction.Spell), CombatSim.FixedDeltaTime);
        Assert.Equal(1, recorder.Samples.Count);
        Assert.Equal((int)HeroAction.Spell, recorder.Samples.Labels[0]);

        sim.Hero.SpellCooldown.TryUse(); // le sort recharge : "sort" compte comme "attendre"
        Assert.Equal(HeroAction.Idle, ObservationRecorder.Effective(sim.Hero, HeroAction.Spell));
    }

    [Fact]
    public void Le_cerveau_apprend_a_predire_un_joueur()
    {
        var train = new ObservationRecorder();
        for (int k = 0; k < 15; k++)
            FightRunner.Run(new CombatSettings(), new StyleBot(BotProfile.Mage, k), new RuleBasedBoss(k), train);
        var test = new ObservationRecorder();
        for (int k = 0; k < 5; k++)
            FightRunner.Run(new CombatSettings(), new StyleBot(BotProfile.Mage, 100 + k), new RuleBasedBoss(100 + k), test);

        PlayerModel model = PlayerModel.CreateNew(1);
        double before = model.Accuracy(test.Samples);
        model.Train(train.Samples, epochs: 10, learningRate: 0.05, batchSize: 32, seed: 1);
        double after = model.Accuracy(test.Samples);

        int[] counts = test.Samples.CountPerAction();
        double baseline = (double)counts.Max() / test.Samples.Count;
        Assert.True(after > baseline + 0.1, $"Le cerveau ({after:P0}) doit battre la réponse naïve ({baseline:P0}).");
        Assert.True(after > before);
    }

    [Fact]
    public void La_memoire_et_le_cerveau_se_sauvegardent_a_l_identique()
    {
        var recorder = new ObservationRecorder();
        FightRunner.Run(new CombatSettings(), new HabitBot(1), new RuleBasedBoss(1), recorder);
        SampleSet reloaded = SampleSet.FromBytes(recorder.Samples.ToBytes());
        Assert.Equal(recorder.Samples.Labels, reloaded.Labels);
        Assert.Equal(recorder.Samples.Features[5], reloaded.Features[5]);

        PlayerModel model = PlayerModel.CreateNew(3);
        PlayerModel copy = PlayerModel.FromBytes(model.ToBytes());
        Assert.Equal(model.Predict(reloaded.Features[5]), copy.Predict(reloaded.Features[5]));
    }

    [Fact]
    public void Le_roi_demon_adaptatif_bat_plus_souvent_que_le_roi_demon_a_regles()
    {
        int ruleWins = 0, adaptiveWins = 0;
        PlayerModel model = PlayerModel.CreateNew(1);
        var data = new ObservationRecorder();
        for (int k = 0; k < 20; k++)
            FightRunner.Run(new CombatSettings(), new StyleBot(BotProfile.Equilibre, 500 + k), new RuleBasedBoss(k), data);
        model.Train(data.Samples, epochs: 10, learningRate: 0.05, batchSize: 32, seed: 1);

        for (int k = 0; k < 30; k++)
        {
            if (FightRunner.Run(new CombatSettings(), new StyleBot(BotProfile.Dasheur, k), new RuleBasedBoss(k)).BossWon) ruleWins++;
            if (FightRunner.Run(new CombatSettings(), new StyleBot(BotProfile.Dasheur, k), new AdaptiveBoss(model, k)).BossWon) adaptiveWins++;
        }
        Assert.True(adaptiveWins > ruleWins, $"Adaptatif {adaptiveWins}/30 contre règles {ruleWins}/30.");
    }
}
