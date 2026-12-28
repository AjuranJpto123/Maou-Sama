using System;
using System.IO;
using MaouSama.Core;
using UnityEngine;

namespace MaouSama.Game
{
    /// <summary>
    /// La mémoire du Roi Démon, sauvegardée entre les sessions de jeu :
    ///   - son cerveau (PlayerModel), adapté au joueur ;
    ///   - tout ce qu'il a observé du joueur (les exemples pour s'entraîner) ;
    ///   - la progression (cycle, victoires, défaites).
    /// Au tout premier lancement, il part du cerveau "de base" livré avec le jeu (StreamingAssets),
    /// entraîné en laboratoire sur des joueurs simulés.
    /// </summary>
    public sealed class BossMemory
    {
        [Serializable]
        public sealed class Progress
        {
            public int cycle = 1;
            public int bossDefeats;   // le Roi Démon est tombé
            public int heroDefeats;   // le héros est tombé
        }

        public PlayerModel Model { get; set; }
        public SampleSet Memory { get; private set; } = new SampleSet();
        public SampleSet Rehearsal { get; private set; } = new SampleSet();
        public Progress State { get; private set; } = new Progress();

        /// <summary>Faux en mode démo : on ne touche pas à la vraie mémoire du joueur.</summary>
        public bool Persistent { get; }

        public string Status { get; private set; } = "";

        private static string Folder => Path.Combine(Application.persistentDataPath, "MaouSama");
        private static string ModelPath => Path.Combine(Folder, "player_model.nnb");
        private static string MemoryPath => Path.Combine(Folder, "observations.bin");
        private static string ProgressPath => Path.Combine(Folder, "progress.json");
        private static string BaseModelPath => Path.Combine(Application.streamingAssetsPath, "MaouSama", "player_model_base.nnb");
        private static string RehearsalPath => Path.Combine(Application.streamingAssetsPath, "MaouSama", "rehearsal.bin");

        public BossMemory(bool persistent)
        {
            Persistent = persistent;
            Load();
        }

        private void Load()
        {
            Rehearsal = TryRead(RehearsalPath, SampleSet.FromBytes) ?? new SampleSet();

            if (Persistent && File.Exists(ModelPath))
            {
                Model = TryRead(ModelPath, PlayerModel.FromBytes);
                Memory = TryRead(MemoryPath, SampleSet.FromBytes) ?? new SampleSet();
                State = TryReadJson(ProgressPath) ?? new Progress();
            }

            if (Model != null)
            {
                Status = $"Le Roi Démon se souvient de vous : {Memory.Count} actions observées, cycle {State.cycle}.";
                return;
            }

            Model = TryRead(BaseModelPath, PlayerModel.FromBytes);
            Memory = new SampleSet();
            State = new Progress();
            Status = Model != null
                ? "Le Roi Démon ne vous connaît pas encore (cerveau de base)."
                : "Cerveau de base introuvable : le Roi Démon part de zéro.";
            if (Model == null) Model = PlayerModel.CreateNew(Environment.TickCount);
        }

        public void Save()
        {
            if (!Persistent) return;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(ModelPath, Model.ToBytes());
                File.WriteAllBytes(MemoryPath, Memory.ToBytes());
                File.WriteAllText(ProgressPath, JsonUtility.ToJson(State, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Maou-Sama] Sauvegarde impossible : " + e.Message);
            }
        }

        /// <summary>Le Roi Démon oublie tout du joueur (retour au cerveau de base, cycle 1).</summary>
        public void Forget()
        {
            if (Persistent && Directory.Exists(Folder))
            {
                foreach (string path in new[] { ModelPath, MemoryPath, ProgressPath })
                    if (File.Exists(path)) File.Delete(path);
            }
            Model = null;
            Load();
        }

        private static T TryRead<T>(string path, Func<byte[], T> parse) where T : class
        {
            try
            {
                return File.Exists(path) ? parse(File.ReadAllBytes(path)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Maou-Sama] Lecture impossible de {path} : {e.Message}");
                return null;
            }
        }

        private static Progress TryReadJson(string path)
        {
            try
            {
                return File.Exists(path) ? JsonUtility.FromJson<Progress>(File.ReadAllText(path)) : null;
            }
            catch
            {
                return null;
            }
        }
    }
}
