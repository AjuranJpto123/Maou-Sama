using System;
using System.Collections.Generic;

namespace NeuralNet
{
    public class NeuralNetwork
    {
        private readonly List<DenseLayer> layers;

        public IReadOnlyList<DenseLayer> Layers => layers;
        public int InputSize => layers[0].InputSize;
        public int OutputSize => layers[layers.Count - 1].OutputSize;

        public NeuralNetwork(int[] layerSizes, ActivationType hiddenActivation, int seed)
        {
            if (layerSizes.Length < 2)
            {
                throw new ArgumentException("Le réseau doit avoir au moins une couche d'entrée et une couche de sortie.");
            }

            var rng = new Random(seed);
            layers = new List<DenseLayer>();

            for (int l = 0; l < layerSizes.Length - 1; l++)
            {
                bool isOutputLayer = l == layerSizes.Length - 2;
                ActivationType activation = isOutputLayer ? ActivationType.Softmax : hiddenActivation;

                var layer = new DenseLayer(layerSizes[l], layerSizes[l + 1], activation);
                layer.InitializeRandom(rng);
                layers.Add(layer);
            }
        }

        public NeuralNetwork(List<DenseLayer> layers)
        {
            this.layers = layers;
        }

        public double[] Predict(double[] input)
        {
            double[] activation = input;
            foreach (DenseLayer layer in layers)
            {
                activation = layer.Forward(activation);
            }
            return activation;
        }

        public int PredictClass(double[] input)
        {
            return ArgMax(Predict(input));
        }

        public static int ArgMax(double[] values)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
            {
                if (values[i] > values[best])
                {
                    best = i;
                }
            }
            return best;
        }

        public double ComputeLoss(double[] input, double[] target)
        {
            return Loss.CrossEntropy(Predict(input), target);
        }

        public double Backpropagate(double[] input, double[] target)
        {
            double[] output = Predict(input);
            double[] delta = Loss.SoftmaxCrossEntropyDelta(output, target);

            for (int l = layers.Count - 1; l >= 0; l--)
            {
                double[] inputGradient = layers[l].Backward(delta);
                if (l > 0)
                {
                    delta = layers[l - 1].OutputGradientToDelta(inputGradient);
                }
            }

            return Loss.CrossEntropy(output, target);
        }

        public void ApplyGradients(double learningRate, int batchSize)
        {
            foreach (DenseLayer layer in layers)
            {
                layer.ApplyGradients(learningRate, batchSize);
            }
        }
    }
}