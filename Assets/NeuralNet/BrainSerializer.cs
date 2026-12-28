using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NeuralNet
{
    /// <summary>
    /// Sauvegarde et recharge un réseau dans un fichier binaire.
    /// Format : "NNB1", nombre de couches, puis pour chaque couche :
    /// taille d'entrée, taille de sortie, activation, poids, biais.
    /// </summary>
    public static class BrainSerializer
    {
        private const string Magic = "NNB1";

        public static void Save(NeuralNetwork network, string path)
        {
            using (FileStream stream = File.Create(path))
            {
                Save(network, stream);
            }
        }

        public static NeuralNetwork Load(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            {
                return Load(stream);
            }
        }

        public static void Save(NeuralNetwork network, Stream stream)
        {
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(Magic);
                writer.Write(network.Layers.Count);

                foreach (DenseLayer layer in network.Layers)
                {
                    writer.Write(layer.InputSize);
                    writer.Write(layer.OutputSize);
                    writer.Write((int)layer.Activation);

                    for (int o = 0; o < layer.OutputSize; o++)
                    {
                        for (int i = 0; i < layer.InputSize; i++)
                        {
                            writer.Write(layer.Weights[o, i]);
                        }
                    }

                    for (int o = 0; o < layer.OutputSize; o++)
                    {
                        writer.Write(layer.Biases[o]);
                    }
                }
            }
        }

        public static NeuralNetwork Load(Stream stream)
        {
            using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
            {
                if (reader.ReadString() != Magic)
                {
                    throw new InvalidDataException("Ce fichier n'est pas un cerveau NeuralNet.");
                }

                int layerCount = reader.ReadInt32();
                var layers = new List<DenseLayer>();

                for (int l = 0; l < layerCount; l++)
                {
                    int inputSize = reader.ReadInt32();
                    int outputSize = reader.ReadInt32();
                    var activation = (ActivationType)reader.ReadInt32();

                    var layer = new DenseLayer(inputSize, outputSize, activation);

                    for (int o = 0; o < outputSize; o++)
                    {
                        for (int i = 0; i < inputSize; i++)
                        {
                            layer.Weights[o, i] = reader.ReadDouble();
                        }
                    }

                    for (int o = 0; o < outputSize; o++)
                    {
                        layer.Biases[o] = reader.ReadDouble();
                    }

                    layers.Add(layer);
                }

                return new NeuralNetwork(layers);
            }
        }
    }
}
