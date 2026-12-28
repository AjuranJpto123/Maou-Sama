using System;

namespace NeuralNet
{
    public class DenseLayer
    {
        public int InputSize { get; }
        public int OutputSize { get; }
        public ActivationType Activation { get; }

        // Weights[o, i] = poids de la connexion entre l'entrée i et le neurone o.
        public double[,] Weights { get; }
        public double[] Biases { get; }

        // Les corrections accumulées pendant un mini-lot, appliquées ensuite par ApplyGradients.
        public double[,] WeightGradients { get; }
        public double[] BiasGradients { get; }

        // Ce que la couche a vu et calculé lors du dernier Forward.
        // La rétropropagation en a besoin.
        private double[] lastInput;
        private double[] lastZ;
        private double[] lastOutput;

        public DenseLayer(int inputSize, int outputSize, ActivationType activation)
        {
            InputSize = inputSize;
            OutputSize = outputSize;
            Activation = activation;

            Weights = new double[outputSize, inputSize];
            Biases = new double[outputSize];
            WeightGradients = new double[outputSize, inputSize];
            BiasGradients = new double[outputSize];
        }

        public void InitializeRandom(Random rng)
        {
         double std = Activation == ActivationType.ReLU
                ? Math.Sqrt(2.0 / InputSize)
                : Math.Sqrt(1.0 / InputSize);

            for (int o = 0; o < OutputSize; o++)
            {
                for (int i = 0; i < InputSize; i++)
                {
                    Weights[o, i] = NextGaussian(rng) * std;
                }
                Biases[o] = 0;
            }
        }

        /// <summary>Nombre aléatoire selon une loi normale (méthode de Box-Muller).</summary>
        private static double NextGaussian(Random rng)
        {
            double u1 = 1.0 - rng.NextDouble(); // dans ]0, 1], pour éviter Log(0)
            double u2 = rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }

        /// <summary>
        /// Passe avant : calcule la sortie de chaque neurone.
        /// z[o] = biais[o] + somme(poids[o, i] * entrée[i]), puis sortie[o] = activation(z[o]).
        /// </summary>
        public double[] Forward(double[] input)
        {
            if (input.Length != InputSize)
            {
                throw new ArgumentException(
                    "La couche attend " + InputSize + " entrées mais en a reçu " + input.Length);
            }

            lastInput = input;
            lastZ = new double[OutputSize];
            lastOutput = new double[OutputSize];

            for (int o = 0; o < OutputSize; o++)
            {
                double z = Biases[o];
                for (int i = 0; i < InputSize; i++)
                {
                    z += Weights[o, i] * input[i];
                }
                lastZ[o] = z;
            }

            Activations.Apply(Activation, lastZ, lastOutput);
            return lastOutput;
        }

        /// <summary>
        /// Passe arrière.
        /// delta[o] = de combien la perte change quand z[o] change (dPerte/dz).
        /// 1) accumule les gradients des poids et des biais de cette couche ;
        /// 2) renvoie dPerte/d(entrée), que la couche précédente utilisera.
        /// </summary>
        public double[] Backward(double[] delta)
        {
            var inputGradient = new double[InputSize];

            for (int o = 0; o < OutputSize; o++)
            {
                // z = biais + ... donc dz/dbiais = 1
                BiasGradients[o] += delta[o];

                for (int i = 0; i < InputSize; i++)
                {
                    // z = ... + poids * entrée donc dz/dpoids = entrée
                    WeightGradients[o, i] += delta[o] * lastInput[i];

                    // et dz/dentrée = poids : l'erreur remonte vers l'entrée i
                    // proportionnellement au poids de la connexion.
                    inputGradient[i] += Weights[o, i] * delta[o];
                }
            }

            return inputGradient;
        }

        /// <summary>
        /// Convertit dPerte/d(sortie) en dPerte/dz,
        /// en multipliant par la dérivée de l'activation (règle de la chaîne).
        /// </summary>
        public double[] OutputGradientToDelta(double[] outputGradient)
        {
            var delta = new double[OutputSize];
            for (int o = 0; o < OutputSize; o++)
            {
                delta[o] = outputGradient[o] * Activations.Derivative(Activation, lastZ[o], lastOutput[o]);
            }
            return delta;
        }

        /// <summary>
        /// Descente de gradient : on déplace chaque poids un petit peu
        /// dans la direction qui fait baisser la perte, puis on remet les gradients à zéro.
        /// </summary>
        public void ApplyGradients(double learningRate, int batchSize)
        {
            // On divise par la taille du lot pour utiliser la MOYENNE des gradients.
            double step = learningRate / batchSize;

            for (int o = 0; o < OutputSize; o++)
            {
                Biases[o] -= step * BiasGradients[o];
                BiasGradients[o] = 0;

                for (int i = 0; i < InputSize; i++)
                {
                    Weights[o, i] -= step * WeightGradients[o, i];
                    WeightGradients[o, i] = 0;
                }
            }
        }
    }
}