using System;

namespace NeuralNet
{
    public static class Loss
    {
        // <summary>
        /// Entropie croisée : -log(probabilité donnée à la bonne réponse).
        /// 100 % sur la bonne réponse donne 0 ; 1 % donne environ 4,6.
        /// </summary>
        public static double CrossEntropy(double[] predicted, double[] target)
        {
            double loss = 0;
            for (int i = 0; i < predicted.Length; i++)
            {
                if (target[i] > 0)
                {
                    loss -= target[i] * Math.Log(Math.Max(predicted[i], 1e-12));
                }
            }
            return loss;
        }
        /// <summary>
        /// Avec Softmax en sortie et l'entropie croisée comme perte,
        /// les maths se simplifient : dPerte/dz = prédiction - cible.
        /// </summary>
        public static double[] SoftmaxCrossEntropyDelta(double[] predicted, double[] target)
        {
            var delta = new double[predicted.Length];
            for (int i = 0; i < predicted.Length; i++)
            {
                delta[i] = predicted[i] - target[i];
            }
            return delta;
        }
    }
}