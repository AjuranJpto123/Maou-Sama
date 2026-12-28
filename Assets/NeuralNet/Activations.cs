using System;

namespace NeuralNet
{
    public enum ActivationType
    {
        Linear,
        ReLU,
        Sigmoid,
        Tanh,
        Softmax
    }

    public static class Activations
    {
        // Applique l'activation à chaque valeur de z et écrit le résultat dans output.
        public static void Apply(ActivationType type, double[] z, double[] output)
        {
            if (type == ActivationType.Softmax)
            {
                Softmax(z, output);
                return;
            }

            for (int i = 0; i < z.Length; i++)
            {
                output[i] = ApplySingle(type, z[i]);
            }
        }

        private static double ApplySingle(ActivationType type, double x)
        {
            switch (type)
            {
                case ActivationType.Linear:
                    return x;
                case ActivationType.ReLU:
                    return x > 0 ? x : 0;
                case ActivationType.Sigmoid:
                    return 1.0 / (1.0 + Math.Exp(-x));
                case ActivationType.Tanh:
                    return Math.Tanh(x);
                default:
                    throw new ArgumentException($"Unsupported activation type: {type}");
            }
        }

        /// Dérivée de l'activation : f'(z).
        public static double Derivative(ActivationType type, double z, double a)
        {
            switch(type)
            {
                case ActivationType.Linear:
                    return 1.0;
                case ActivationType.ReLU:
                    return z > 0 ? 1.0 : 0.0;
                case ActivationType.Sigmoid:
                    return a * (1.0 - a); // where a = sigmoid(z)
                case ActivationType.Tanh:
                    return 1.0 - a * a; // where a = tanh(z)
                default:
                    throw new ArgumentException($"Unsupported activation type: {type}");
            }
        }

        /// Transforme des scores quelconques en probabilités positives dont la somme vaut 1.
        public static void Softmax(double[] z, double[] output)
        {
            double max = z[0];
            for (int i = 0; i < z.Length; i++)
            {
                if (z[i] > max) max = z[i];
            }

            double sum = 0.0;
            for (int i = 0; i < z.Length; i++)
            {
                output[i] = Math.Exp(z[i] - max);
                sum += output[i];
            }

            for (int i = 0; i < z.Length; i++)
            {
                output[i] /= sum;
            }
        }
    }
}