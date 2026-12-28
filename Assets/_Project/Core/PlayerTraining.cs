using System;

namespace MaouSama.Core
{
    /// <summary>
    /// Phase U4 : l'entraînement du cerveau du Roi Démon ENTRE deux cycles.
    /// Le même code sert dans le jeu (Unity) et dans le laboratoire (simulations).
    /// </summary>
    public static class PlayerTraining
    {
        public const int Epochs = 6;
        public const double LearningRate = 0.04;
        public const int BatchSize = 32;

        /// <summary>Taille maximale de la mémoire du joueur (les exemples les plus récents).</summary>
        public const int MemoryLimit = 20000;

        /// <summary>
        /// Adapte le cerveau au joueur, à partir de tout ce qu'il a vu de lui ("memory").
        ///
        /// Révision : on mélange aux exemples du joueur autant d'exemples "de base" (d'autres joueurs) tirés au hasard,
        /// avec un poids moindre. Sans ça, quelques combats suffiraient à fausser ses probabilités
        /// (il oublierait ce qu'il savait de général sur le combat). Le joueur reste majoritaire : c'est lui qu'il apprend.
        /// </summary>
        public static double AdaptBetweenCycles(PlayerModel model, SampleSet memory, SampleSet rehearsal, int seed)
        {
            if (memory == null || memory.Count == 0) return 0;

            var mix = new SampleSet();
            mix.AddRange(memory);

            if (rehearsal != null && rehearsal.Count > 0)
            {
                var random = new Random(seed);
                int count = Math.Min(rehearsal.Count, memory.Count / 2);
                for (int k = 0; k < count; k++)
                {
                    int index = random.Next(rehearsal.Count);
                    mix.Add(rehearsal.Features[index], rehearsal.Labels[index]);
                }
            }

            return model.Train(mix, Epochs, LearningRate, BatchSize, seed);
        }
    }
}
