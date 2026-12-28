using System;
using System.Collections.Generic;
using System.IO;
using NeuralNet;

namespace MaouSama.Core
{
    /// <summary>
    /// Des exemples "situation → action du joueur", accumulés combat après combat.
    /// Sauvegardables en binaire (valeurs exactes).
    /// </summary>
    public sealed class SampleSet
    {
        private const string Magic = "MSAMP1";

        public List<double[]> Features { get; } = new List<double[]>();
        public List<int> Labels { get; } = new List<int>();
        public int Count => Labels.Count;

        public void Add(double[] features, int label)
        {
            Features.Add(features);
            Labels.Add(label);
        }

        public void AddRange(SampleSet other)
        {
            Features.AddRange(other.Features);
            Labels.AddRange(other.Labels);
        }

        /// <summary>Ne garde que les "max" exemples les plus récents.</summary>
        public void KeepLast(int max)
        {
            int extra = Count - max;
            if (extra <= 0) return;
            Features.RemoveRange(0, extra);
            Labels.RemoveRange(0, extra);
        }

        public (double[][] inputs, double[][] targets) ToArrays()
        {
            var inputs = new double[Count][];
            var targets = new double[Count][];
            for (int k = 0; k < Count; k++)
            {
                inputs[k] = Features[k];
                targets[k] = new double[ActionCounts.Hero];
                targets[k][Labels[k]] = 1;
            }
            return (inputs, targets);
        }

        /// <summary>Combien d'exemples de chaque action (pour vérifier l'équilibre).</summary>
        public int[] CountPerAction()
        {
            var counts = new int[ActionCounts.Hero];
            foreach (int label in Labels) counts[label]++;
            return counts;
        }

        public byte[] ToBytes()
        {
            using (var stream = new MemoryStream())
            {
                using (var w = new BinaryWriter(stream))
                {
                    w.Write(Magic);
                    w.Write(Observation.Size);
                    w.Write(Count);
                    for (int k = 0; k < Count; k++)
                    {
                        w.Write(Labels[k]);
                        foreach (double v in Features[k]) w.Write(v);
                    }
                }
                return stream.ToArray();
            }
        }

        public static SampleSet FromBytes(byte[] bytes)
        {
            var set = new SampleSet();
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (r.ReadString() != Magic) throw new InvalidDataException("Ce n'est pas un fichier d'observations.");
                int size = r.ReadInt32();
                if (size != Observation.Size) return set; // ancien format : on repart de zéro
                int count = r.ReadInt32();
                for (int k = 0; k < count; k++)
                {
                    int label = r.ReadInt32();
                    var features = new double[size];
                    for (int i = 0; i < size; i++) features[i] = r.ReadDouble();
                    set.Add(features, label);
                }
            }
            return set;
        }
    }

    /// <summary>
    /// Le cerveau du Roi Démon : un réseau qui PRÉDIT la prochaine action du joueur à partir de la situation.
    /// Entrées : Observation (27 nombres). Sorties : 6 probabilités (attendre, gauche, droite, coup, dash, sort).
    /// </summary>
    public sealed class PlayerModel
    {
        public const int HiddenNeurons = 32;

        public NeuralNetwork Network { get; }

        public PlayerModel(NeuralNetwork network)
        {
            if (network.InputSize != Observation.Size || network.OutputSize != ActionCounts.Hero)
                throw new ArgumentException("Ce cerveau n'a pas la bonne forme (" + Observation.Size + " entrées, " + ActionCounts.Hero + " sorties).");
            Network = network;
        }

        public static PlayerModel CreateNew(int seed) =>
            new PlayerModel(new NeuralNetwork(new[] { Observation.Size, HiddenNeurons, ActionCounts.Hero }, ActivationType.ReLU, seed));

        public double[] Predict(double[] features) => Network.Predict(features);

        public double[] Predict(CombatSim sim) => Network.Predict(Observation.Build(sim));

        /// <summary>Entraîne sur des exemples. Renvoie la perte moyenne de la dernière époque.</summary>
        public double Train(SampleSet data, int epochs, double learningRate, int batchSize, int seed)
        {
            if (data.Count == 0) return 0;
            (double[][] inputs, double[][] targets) = data.ToArrays();
            var trainer = new Trainer(seed) { LearningRate = learningRate, BatchSize = batchSize };
            double loss = 0;
            for (int e = 0; e < epochs; e++) loss = trainer.TrainEpoch(Network, inputs, targets);
            return loss;
        }

        public double Accuracy(SampleSet data)
        {
            if (data.Count == 0) return 0;
            (double[][] inputs, double[][] targets) = data.ToArrays();
            return Trainer.Accuracy(Network, inputs, targets);
        }

        public byte[] ToBytes()
        {
            using (var stream = new MemoryStream())
            {
                BrainSerializer.Save(Network, stream);
                return stream.ToArray();
            }
        }

        public static PlayerModel FromBytes(byte[] bytes)
        {
            using (var stream = new MemoryStream(bytes))
                return new PlayerModel(BrainSerializer.Load(stream));
        }

        public PlayerModel Clone() => FromBytes(ToBytes());
    }
}
