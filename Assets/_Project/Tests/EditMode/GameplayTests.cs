using System.IO;
using MaouSama.Core;
using NUnit.Framework;
using UnityEngine;

namespace MaouSama.Tests
{
    /// <summary>Phases U2 à U5 dans Unity : le combat, le cerveau livré avec le jeu, l'apprentissage entre les cycles.</summary>
    public class GameplayTests
    {
        private static string BaseBrainPath => Path.Combine(Application.streamingAssetsPath, "MaouSama", "player_model_base.nnb");
        private static string RehearsalPath => Path.Combine(Application.streamingAssetsPath, "MaouSama", "rehearsal.bin");

        [Test]
        public void Un_combat_complet_se_joue_et_se_termine()
        {
            FightResult result = FightRunner.Run(new CombatSettings(), new StyleBot(BotProfile.Equilibre, 1), new RuleBasedBoss(1));
            Assert.IsNotNull(result.Winner, "Le combat doit avoir un vainqueur avant le temps limite.");
            Assert.Greater(result.DamageToBoss, 0);
            Assert.Greater(result.DamageToHero, 0);
            TestContext.WriteLine($"Vainqueur : {result.Winner}, durée {result.Duration:0.0} s");
        }

        [Test]
        public void Le_cerveau_de_base_livre_avec_le_jeu_se_charge_et_predit()
        {
            Assert.IsTrue(File.Exists(BaseBrainPath), "Cerveau de base manquant : lancez MaouSama.Lab train.");
            PlayerModel model = PlayerModel.FromBytes(File.ReadAllBytes(BaseBrainPath));

            var sim = new CombatSim(new CombatSettings());
            double[] p = model.Predict(sim);
            Assert.AreEqual(ActionCounts.Hero, p.Length);
            double sum = 0;
            foreach (double v in p) sum += v;
            Assert.AreEqual(1.0, sum, 1e-9, "Les probabilités doivent faire 100 %.");
        }

        [Test]
        public void Le_roi_demon_apprend_entre_deux_cycles_dans_Unity()
        {
            PlayerModel model = File.Exists(BaseBrainPath)
                ? PlayerModel.FromBytes(File.ReadAllBytes(BaseBrainPath))
                : PlayerModel.CreateNew(1);
            SampleSet rehearsal = File.Exists(RehearsalPath) ? SampleSet.FromBytes(File.ReadAllBytes(RehearsalPath)) : new SampleSet();

            // Un cycle : le joueur (un bot) combat le Roi Démon adaptatif, on enregistre, puis il s'entraîne.
            var recorder = new ObservationRecorder();
            var boss = new AdaptiveBoss(model, 7) { Insight = AdaptiveBoss.InsightForCycle(1) };
            FightRunner.Run(new CombatSettings(), new HabitBot(3), boss, recorder);
            Assert.Greater(recorder.Samples.Count, 50, "Le combat doit avoir produit des observations.");

            double before = model.Accuracy(recorder.Samples);
            PlayerTraining.AdaptBetweenCycles(model, recorder.Samples, rehearsal, seed: 1);
            double after = model.Accuracy(recorder.Samples);

            TestContext.WriteLine($"Prédiction du joueur sur ce combat : {before:P0} avant, {after:P0} après l'entraînement.");
            Assert.GreaterOrEqual(after, before, "Après s'être entraîné, il doit mieux connaître ce joueur.");
        }
    }
}
