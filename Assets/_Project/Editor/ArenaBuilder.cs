using System.IO;
using System.Linq;
using MaouSama.Combat;
using MaouSama.Game;
using MaouSama.Hero;
using MaouSama.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MaouSama.EditorTools
{
    /// <summary>
    /// Menu « Maou-Sama » :
    ///   - Construire l'arène : crée la scène de combat (caméra, sol, murs, héros, Roi Démon, chef d'orchestre, interface) ;
    ///   - Démo / Jouer : choisit qui pilote le héros (un bot, ou vous) dans la scène ouverte.
    /// Tous les réglages restent modifiables ensuite dans l'Inspector (objet « Combat »).
    /// </summary>
    public static class ArenaBuilder
    {
        private const string ArtFolder = "Assets/_Project/Art";
        private const string ScenePath = "Assets/_Project/Scenes/Arene.unity";
        private const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        private static readonly Color Background = new Color(0.07f, 0.05f, 0.09f);
        private static readonly Color GroundColor = new Color(0.22f, 0.2f, 0.26f);
        private static readonly Color WallColor = new Color(0.3f, 0.24f, 0.34f);
        private static readonly Color HeroColor = new Color(0.25f, 0.55f, 1f);
        private static readonly Color BossColor = new Color(0.55f, 0.08f, 0.14f);

        [MenuItem("Maou-Sama/Construire l'arène", priority = 0)]
        public static void Build()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Construire l'arène",
                    "La scène Arene existe déjà.\nLa reconstruire ? (vos modifications dans cette scène seront perdues)",
                    "Reconstruire", "Annuler"))
                return;
            BuildScene();
        }

        /// <summary>Construit la scène sans poser de question (utilisé aussi par les tests et le mode batch).</summary>
        public static void BuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Sprite square = EnsureSprite("Carre", round: false);
            Sprite round = EnsureSprite("Rond", round: true);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            if (material == null) Debug.LogWarning("Matériau Sprite-Unlit-Default introuvable : les formes risquent d'être noires sans lumière 2D.");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- Caméra ---
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            cameraObject.transform.position = new Vector3(0f, 3.5f, -10f);
            cameraObject.AddComponent<AudioListener>();

            // --- Arène : sol et murs ---
            var arenaObject = new GameObject("Arène");
            Arena arena = arenaObject.AddComponent<Arena>();
            Block("Sol", arenaObject.transform, square, material, new Vector2(0f, -1f), new Vector2(22f, 2f), GroundColor);
            Block("Mur gauche", arenaObject.transform, square, material, new Vector2(-9.25f, 3f), new Vector2(0.5f, 8f), WallColor);
            Block("Mur droit", arenaObject.transform, square, material, new Vector2(9.25f, 3f), new Vector2(0.5f, 8f), WallColor);
            ArenaCameraFit fit = cameraObject.AddComponent<ArenaCameraFit>();
            Set(fit, "arena", arena);

            // --- Personnages (affichage seulement : le combat se calcule dans la simulation) ---
            FighterView hero = Character("Héros", square, material, new Vector2(-5f, 0.8f), new Vector2(0.8f, 1.6f), HeroColor);
            FighterView boss = Character("Roi Démon", square, material, new Vector2(5f, 1.5f), new Vector2(1.6f, 3f), BossColor);

            // --- Le chef d'orchestre ---
            var combat = new GameObject("Combat");
            HeroInput input = combat.AddComponent<HeroInput>();
            FightDirector director = combat.AddComponent<FightDirector>();
            Set(director, "arena", arena);
            Set(director, "heroView", hero);
            Set(director, "bossView", boss);
            Set(director, "heroInput", input);
            Set(director, "cameraFit", fit);
            Set(director, "projectileSprite", round);
            Set(director, "spriteMaterial", material);

            FightHud hud = new GameObject("Interface").AddComponent<FightHud>();
            Set(hud, "director", director);

            // --- Sauvegarde ---
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Selection.activeGameObject = combat;
            Debug.Log("[Maou-Sama] Arène construite : " + ScenePath + ". Appuyez sur Play pour combattre.");
        }

        // ==================================================================
        //  Qui pilote le héros
        // ==================================================================
        [MenuItem("Maou-Sama/Jouer (vous contrôlez le héros)", priority = 20)]
        public static void PlayAsPlayer() => SetPilot(HeroPilotMode.Joueur);

        [MenuItem("Maou-Sama/Démo : bot Équilibré", priority = 40)]
        public static void DemoBalanced() => SetPilot(HeroPilotMode.DemoEquilibre);

        [MenuItem("Maou-Sama/Démo : bot Bourrin", priority = 41)]
        public static void DemoBrute() => SetPilot(HeroPilotMode.DemoBourrin);

        [MenuItem("Maou-Sama/Démo : bot Mage", priority = 42)]
        public static void DemoMage() => SetPilot(HeroPilotMode.DemoMage);

        [MenuItem("Maou-Sama/Démo : bot Étrange", priority = 43)]
        public static void DemoStrange() => SetPilot(HeroPilotMode.DemoEtrange);

        private static void SetPilot(HeroPilotMode mode)
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Maou-Sama", "Arrêtez d'abord le mode Play.", "OK");
                return;
            }
            FightDirector director = Object.FindFirstObjectByType<FightDirector>();
            if (director == null)
            {
                if (!File.Exists(ScenePath)) BuildScene();
                else EditorSceneManager.OpenScene(ScenePath);
                director = Object.FindFirstObjectByType<FightDirector>();
            }
            if (director == null) return;

            SetEnum(director, "heroPilot", (int)mode);
            Set(director, "demoSpeed", mode == HeroPilotMode.Joueur ? 1f : 1.5f);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            EditorSceneManager.SaveScene(director.gameObject.scene);
            Debug.Log($"[Maou-Sama] Le héros sera piloté par : {mode}. Appuyez sur Play.");
        }

        // ==================================================================
        //  Briques
        // ==================================================================
        private static FighterView Character(string name, Sprite sprite, Material material, Vector2 position, Vector2 size, Color color)
        {
            var root = new GameObject(name);
            root.transform.position = position;

            SpriteRenderer body = Block("Corps", root.transform, sprite, material, Vector2.zero, size, color, order: 1);
            SpriteRenderer marker = Block("Regard", root.transform, sprite, material,
                                          new Vector2(size.x * 0.28f, size.y * 0.28f), new Vector2(0.18f, 0.18f),
                                          Color.Lerp(color, Color.white, 0.7f), order: 2);

            CharacterVisual visual = root.AddComponent<CharacterVisual>();
            Set(visual, "body", body);
            Set(visual, "facingMarker", marker.transform);
            SetColor(visual, "baseColor", color);
            return root.AddComponent<FighterView>();
        }

        private static SpriteRenderer Block(string name, Transform parent, Sprite sprite, Material material,
                                            Vector2 localPosition, Vector2 size, Color color, int order = -10)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (material != null) renderer.sharedMaterial = material;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        /// <summary>Crée (une seule fois) une image blanche carrée ou ronde de 64×64, importée comme sprite de 1 unité.</summary>
        private static Sprite EnsureSprite(string name, bool round)
        {
            string path = $"{ArtFolder}/{name}.png";
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(ArtFolder);
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float alpha = 1f;
                        if (round)
                        {
                            float dx = x + 0.5f - size / 2f, dy = y + 0.5f - size / 2f;
                            alpha = Mathf.Clamp01(size / 2f - Mathf.Sqrt(dx * dx + dy * dy));
                        }
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = size;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void AddToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ==================================================================
        //  Remplir les champs [SerializeField] privés
        // ==================================================================
        private static void Set(Object target, string field, Object value) => Edit(target, field, p => p.objectReferenceValue = value);
        private static void Set(Object target, string field, float value) => Edit(target, field, p => p.floatValue = value);
        private static void SetEnum(Object target, string field, int index) => Edit(target, field, p => p.enumValueIndex = index);
        private static void SetColor(Object target, string field, Color value) => Edit(target, field, p => p.colorValue = value);

        private static void Edit(Object target, string field, System.Action<SerializedProperty> apply)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogError($"[Maou-Sama] Champ « {field} » introuvable sur {target.GetType().Name}.");
                return;
            }
            apply(property);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
