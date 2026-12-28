using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NeuralNet;
using NUnit.Framework;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MaouSama.Tests
{
    /// <summary>
    /// Phase U1 : le moteur NeuralNet se comporte-t-il EXACTEMENT comme dans DessinIA (.NET) ?
    ///
    /// Les réponses "officielles" ont été calculées en .NET et exportées par le Labo de DessinIA :
    ///   dotnet run -c Release --project DessinIA.Labo -- --export-reference "...\Maou-Sama\Assets\_Project\Tests\Reference"
    /// Ces tests refont les mêmes calculs dans Unity et comparent, chiffre à chiffre.
    ///
    /// Lancer : Window > General > Test Runner > EditMode > Run All.
    /// </summary>
    public class NeuralNetParityTests
    {
        private static string Folder => Path.Combine(Application.dataPath, "_Project", "Tests", "Reference");
        private static string BrainPath => Path.Combine(Folder, "formes_784-64-4_relu.nnb");

        // ==================================================================
        //  Lecture du fichier de référence
        // ==================================================================
        private sealed class Reference
        {
            public double[] RandomDraws;

            public double[][] Images;
            public double[][] ExpectedAnswers;

            public int[] TrainingSizes;
            public ActivationType TrainingActivation;
            public int TrainingSeed;
            public double TrainingRate;
            public int TrainingBatch;
            public int TrainingEpochs;
            public double[][] TrainingInputs;
            public double[][] TrainingTargets;
            public double[] ExpectedLosses;
            public double[][] ExpectedFinalAnswers;
        }

        private static Reference cached;

        private static Reference Load()
        {
            if (cached != null) return cached;

            string path = Path.Combine(Folder, "reference.bin");
            Assert.That(File.Exists(path), "Fichier de référence introuvable : " + path +
                        "\nExportez-le depuis DessinIA avec --export-reference.");

            var r = new Reference();
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                Assert.AreEqual("NNREF1", reader.ReadString(), "Ce n'est pas un fichier de référence NNREF1.");

                r.RandomDraws = ReadDoubles(reader, reader.ReadInt32());

                int count = reader.ReadInt32(), inputSize = reader.ReadInt32(), outputSize = reader.ReadInt32();
                r.Images = new double[count][];
                r.ExpectedAnswers = new double[count][];
                for (int k = 0; k < count; k++)
                {
                    r.Images[k] = ReadDoubles(reader, inputSize);
                    r.ExpectedAnswers[k] = ReadDoubles(reader, outputSize);
                }

                r.TrainingSizes = new int[reader.ReadInt32()];
                for (int k = 0; k < r.TrainingSizes.Length; k++) r.TrainingSizes[k] = reader.ReadInt32();
                r.TrainingActivation = (ActivationType)reader.ReadInt32();
                r.TrainingSeed = reader.ReadInt32();
                r.TrainingRate = reader.ReadDouble();
                r.TrainingBatch = reader.ReadInt32();
                r.TrainingEpochs = reader.ReadInt32();

                int examples = reader.ReadInt32();
                int inSize = r.TrainingSizes[0], outSize = r.TrainingSizes[r.TrainingSizes.Length - 1];
                r.TrainingInputs = new double[examples][];
                r.TrainingTargets = new double[examples][];
                for (int k = 0; k < examples; k++)
                {
                    r.TrainingInputs[k] = ReadDoubles(reader, inSize);
                    r.TrainingTargets[k] = ReadDoubles(reader, outSize);
                }

                r.ExpectedLosses = ReadDoubles(reader, r.TrainingEpochs);
                r.ExpectedFinalAnswers = new double[examples][];
                for (int k = 0; k < examples; k++) r.ExpectedFinalAnswers[k] = ReadDoubles(reader, outSize);
            }

            cached = r;
            return r;
        }

        private static double[] ReadDoubles(BinaryReader reader, int count)
        {
            var values = new double[count];
            for (int k = 0; k < count; k++) values[k] = reader.ReadDouble();
            return values;
        }

        private static double MaxDifference(double[] a, double[] b)
        {
            Assert.AreEqual(a.Length, b.Length, "Tailles différentes");
            double max = 0;
            for (int k = 0; k < a.Length; k++) max = Math.Max(max, Math.Abs(a[k] - b[k]));
            return max;
        }

        private static void Report(string message)
        {
            Debug.Log("[U1] " + message);
            TestContext.WriteLine(message);
        }

        // ==================================================================
        //  Les tests
        // ==================================================================

        [Test]
        public void Le_hasard_tire_les_memes_nombres_qu_en_dotnet()
        {
            // Si Random(42) tirait d'autres nombres dans Unity, les réseaux démarreraient avec
            // d'autres poids et l'entraînement mélangerait les exemples autrement.
            Reference r = Load();
            var random = new System.Random(42);
            for (int k = 0; k < r.RandomDraws.Length; k++)
            {
                Assert.AreEqual(r.RandomDraws[k], random.NextDouble(), 0.0, $"Tirage n°{k + 1} différent");
            }
            Report($"Random(42) : les {r.RandomDraws.Length} premiers tirages sont identiques à .NET.");
        }

        [Test]
        public void Le_cerveau_des_formes_donne_les_memes_reponses()
        {
            Reference r = Load();
            NeuralNetwork brain = BrainSerializer.Load(BrainPath);

            double worst = 0;
            int identical = 0;
            for (int k = 0; k < r.Images.Length; k++)
            {
                double diff = MaxDifference(r.ExpectedAnswers[k], brain.Predict(r.Images[k]));
                worst = Math.Max(worst, diff);
                if (diff == 0) identical++;
            }

            Report($"Réponses : {identical}/{r.Images.Length} images identiques au bit près, écart maximal {worst:E2}.");
            Assert.Less(worst, 1e-12, "Le cerveau ne répond pas comme en .NET.");
        }

        [Test]
        public void Le_meme_entrainement_donne_le_meme_resultat()
        {
            Reference r = Load();
            var network = new NeuralNetwork(r.TrainingSizes, r.TrainingActivation, r.TrainingSeed);
            var trainer = new Trainer(r.TrainingSeed) { LearningRate = r.TrainingRate, BatchSize = r.TrainingBatch };

            double worstLoss = 0;
            for (int e = 0; e < r.TrainingEpochs; e++)
            {
                double loss = trainer.TrainEpoch(network, r.TrainingInputs, r.TrainingTargets);
                worstLoss = Math.Max(worstLoss, Math.Abs(loss - r.ExpectedLosses[e]));
            }

            double worstAnswer = 0;
            for (int k = 0; k < r.TrainingInputs.Length; k++)
                worstAnswer = Math.Max(worstAnswer, MaxDifference(r.ExpectedFinalAnswers[k], network.Predict(r.TrainingInputs[k])));

            Report($"Apprentissage ({r.TrainingEpochs} époques) : écart maximal sur la perte {worstLoss:E2}, " +
                   $"sur les réponses finales {worstAnswer:E2}. Perte finale {r.ExpectedLosses[r.TrainingEpochs - 1]:0.000000}.");
            Assert.Less(worstLoss, 1e-9, "La courbe de perte diffère de .NET.");
            Assert.Less(worstAnswer, 1e-9, "Les réponses après entraînement diffèrent de .NET.");
        }

        [Test]
        public void Un_cerveau_sauvegarde_dans_Unity_se_recharge_a_l_identique()
        {
            Reference r = Load();
            NeuralNetwork brain = BrainSerializer.Load(BrainPath);

            string path = Path.Combine(Application.temporaryCachePath, "test_sauvegarde.nnb");
            BrainSerializer.Save(brain, path);
            NeuralNetwork reloaded = BrainSerializer.Load(path);
            File.Delete(path);

            for (int k = 0; k < 10; k++)
                Assert.AreEqual(0.0, MaxDifference(brain.Predict(r.Images[k]), reloaded.Predict(r.Images[k])));
            Report("Sauvegarde puis rechargement dans Unity : réponses identiques au bit près.");
        }

        [Test]
        public void Predict_est_assez_rapide_pour_un_jeu()
        {
            Reference r = Load();
            NeuralNetwork shapes = BrainSerializer.Load(BrainPath);

            // Un réseau de la taille prévue pour le boss : ~16 observations → 32 → 6 actions.
            var bossSized = new NeuralNetwork(new[] { 16, 32, 6 }, ActivationType.ReLU, 1);
            var observation = new double[16];
            for (int k = 0; k < observation.Length; k++) observation[k] = k / 16.0;

            double shapesMs = MeasureMilliseconds(() => shapes.Predict(r.Images[0]), 2000);
            double bossMs = MeasureMilliseconds(() => bossSized.Predict(observation), 20000);

            Report($"Vitesse : {shapesMs:0.000} ms par Predict pour 784→64→4, {bossMs * 1000:0.0} µs pour 16→32→6 " +
                   $"(soit environ {(int)(16.0 / bossMs)} prédictions possibles par image à 60 images/s).");
            Assert.Less(shapesMs, 1.0, "Predict 784→64→4 trop lent.");
            Assert.Less(bossMs, 0.1, "Predict 16→32→6 trop lent.");
        }

        private static double MeasureMilliseconds(Action action, int repetitions)
        {
            for (int k = 0; k < 100; k++) action(); // échauffement
            var clock = Stopwatch.StartNew();
            for (int k = 0; k < repetitions; k++) action();
            clock.Stop();
            return clock.Elapsed.TotalMilliseconds / repetitions;
        }
    }
}
