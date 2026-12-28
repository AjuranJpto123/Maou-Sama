using System;

namespace NeuralNet
{
    /// <summary>
    /// Entraîne un réseau par descente de gradient sur des mini-lots.
    /// </summary>
    public class Trainer
    {
        /// <summary>Taille des pas de correction. Trop grand : ça diverge. Trop petit : ça traîne.</summary>
        public double LearningRate { get; set; } = 0.1;
        /// <summary>Nombre d'exemples traités avant chaque correction des poids.</summary>
        public int BatchSize { get; set; } = 32;

        private readonly Random rng;

        public Trainer(int seed)
        {
            rng = new Random(seed);
        }
        /// <summary>
        /// Une époque = un passage sur tous les exemples, dans un ordre mélangé.
        /// Renvoie la perte moyenne de l'époque.
        /// </summary>
        public double TrainEpoch(NeuralNetwork network, double[][] inputs, double[][] targets)
        {
            int count = inputs.Length;
            // On mélange l'ordre des exemples à chaque époque (mélange de Fisher-Yates),
            // pour que le réseau n'apprenne pas l'ordre des données.
            int[] order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i;
            for(int i = count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int temp = order[i];
                order[i] = order[j];
                order[j] = temp;
            }
            double totalLoss = 0;
            for (int start = 0; start < count; start += BatchSize)
            {
                int end = Math.Min(start + BatchSize, count);

                for(int k = start; k < end; k++)
                {
                    int index = order[k];
                    totalLoss += network.Backpropagate(inputs[index], targets[index]);
                }
                network.ApplyGradients(LearningRate, end - start);
            }
            return totalLoss / count;
        }
        /// <summary>Proportion d'exemples correctement classés, entre 0 et 1.</summary>
        public static double Accuracy(NeuralNetwork network, double[][] inputs, double [][] targets)
        {
            int correct = 0;
            for (int i = 0; i < inputs.Length; i++)
            {
                if (network.PredictClass(inputs[i]) == NeuralNetwork.ArgMax(targets[i]))
                {
                    correct++;
                }
            }
            return (double)correct / inputs.Length;
        }
    }
}