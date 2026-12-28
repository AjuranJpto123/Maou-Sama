using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MaouSama.Combat;
using MaouSama.Core;
using MaouSama.Hero;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MaouSama.Game
{
    /// <summary>Qui pilote le héros.</summary>
    public enum HeroPilotMode
    {
        Joueur,
        DemoBourrin,
        DemoMage,
        DemoDasheur,
        DemoPrudent,
        DemoEquilibre,
        DemoEtrange,
    }

    public enum FightState
    {
        Intro,     // "Cycle 3"
        Fighting,
        Fallen,    // quelqu'un est tombé
        Training,  // le Roi Démon étudie le joueur avant de se relever
    }

    /// <summary>Un petit texte qui s'envole au-dessus d'un personnage (dégâts, "PARÉ !"…).</summary>
    public struct Popup
    {
        public Vector3 World;
        public string Text;
        public Color Color;
        public float Age;
    }

    /// <summary>
    /// Le chef d'orchestre du jeu :
    ///   - fait avancer la simulation du combat (MaouSama.Core) à 60 pas fixes par seconde ;
    ///   - transmet les ordres du joueur (ou d'un bot en démo) et ceux du Roi Démon ;
    ///   - enregistre ce que fait le joueur (U3) ;
    ///   - entre deux cycles, entraîne le cerveau du Roi Démon en arrière-plan (U4) puis le relance, plus clairvoyant (U5) ;
    ///   - affiche : positions, sorts, flashs, tremblements, micro-pauses à l'impact.
    /// </summary>
    public sealed class FightDirector : MonoBehaviour
    {
        [Header("Le combat (réglages de la simulation)")]
        [SerializeField] private CombatSettings settings = new CombatSettings();

        [Header("Qui joue")]
        [SerializeField, Tooltip("Joueur = vous. Démo = un bot joue le héros (la mémoire du Roi Démon n'est alors pas sauvegardée).")]
        private HeroPilotMode heroPilot = HeroPilotMode.Joueur;
        [SerializeField, Range(0.25f, 4f), Tooltip("Vitesse du jeu en démo")] private float demoSpeed = 1f;
        [SerializeField, Tooltip("Décoché : le Roi Démon à règles fixes, qui n'apprend rien (pour comparer).")]
        private bool adaptiveBoss = true;

        [Header("Rythme")]
        [SerializeField] private float introDuration = 1.4f;
        [SerializeField] private float fallenDuration = 1.8f;
        [SerializeField] private float minTrainingDuration = 2.8f;

        [Header("Liens (remplis par « Construire l'arène »)")]
        [SerializeField] private Arena arena;
        [SerializeField] private FighterView heroView;
        [SerializeField] private FighterView bossView;
        [SerializeField] private HeroInput heroInput;
        [SerializeField] private ArenaCameraFit cameraFit;
        [SerializeField] private Sprite projectileSprite;
        [SerializeField] private Material spriteMaterial;

        public CombatSim Sim { get; private set; }
        public FightState State { get; private set; }
        public float StateTime { get; private set; }
        public BossMemory Memory { get; private set; }
        public AdaptiveBoss BossBrain { get; private set; }
        public bool IsAdaptive => adaptiveBoss;
        public HeroPilotMode PilotMode => heroPilot;
        public int Cycle => Memory.State.cycle;
        public string Banner { get; private set; } = "";
        public string SubBanner { get; private set; } = "";
        public int ObservedThisFight => recorder?.Samples.Count ?? 0;
        public List<Popup> Popups { get; } = new List<Popup>();

        private IHeroPilot pilot;
        private RuleBasedBoss ruleBoss;
        private ObservationRecorder recorder;
        private Task<PlayerModel> training;
        private bool lastFightBossDown;
        private float accumulator;
        private float hitstop;
        private readonly Dictionary<int, GameObject> projectileViews = new Dictionary<int, GameObject>();

        // ==================================================================
        //  Démarrage
        // ==================================================================
        /// <summary>Start (et non Awake) : tous les autres objets de la scène sont alors initialisés.</summary>
        private void Start()
        {
            if (arena != null)
            {
                settings.arena.minX = arena.MinX;
                settings.arena.maxX = arena.MaxX;
            }

            Memory = new BossMemory(persistent: heroPilot == HeroPilotMode.Joueur);
            Debug.Log("[Maou-Sama] " + Memory.Status);

            int seed = Environment.TickCount;
            pilot = CreatePilot(heroPilot, seed);
            BossBrain = new AdaptiveBoss(Memory.Model, seed + 1);
            ruleBoss = new RuleBasedBoss(seed + 2);
            StartCycle();
        }

        private IHeroPilot CreatePilot(HeroPilotMode mode, int seed)
        {
            switch (mode)
            {
                case HeroPilotMode.DemoBourrin: return new StyleBot(BotProfile.Bourrin, seed);
                case HeroPilotMode.DemoMage: return new StyleBot(BotProfile.Mage, seed);
                case HeroPilotMode.DemoDasheur: return new StyleBot(BotProfile.Dasheur, seed);
                case HeroPilotMode.DemoPrudent: return new StyleBot(BotProfile.Prudent, seed);
                case HeroPilotMode.DemoEquilibre: return new StyleBot(BotProfile.Equilibre, seed);
                case HeroPilotMode.DemoEtrange: return new HabitBot(seed);
                default: return heroInput;
            }
        }

        private void StartCycle()
        {
            Sim = new CombatSim(settings);
            recorder = new ObservationRecorder();
            BossBrain.Model = Memory.Model;
            BossBrain.Insight = AdaptiveBoss.InsightForCycle(Cycle);
            ClearProjectiles();
            Popups.Clear();
            accumulator = 0f;

            Banner = $"Cycle {Cycle}";
            SubBanner = Memory.Memory.Count == 0
                ? "Le Roi Démon vous attend."
                : $"Le Roi Démon a étudié {Memory.Memory.Count} de vos actions.";
            Enter(FightState.Intro);
            Render();
        }

        // ==================================================================
        //  Boucle
        // ==================================================================
        private void Update()
        {
            if (Sim == null) return;
            StateTime += Time.unscaledDeltaTime;
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) ForgetPlayer();

            switch (State)
            {
                case FightState.Intro:
                    if (StateTime >= introDuration) Enter(FightState.Fighting);
                    break;

                case FightState.Fighting:
                    RunSimulation(Time.deltaTime * (heroPilot == HeroPilotMode.Joueur ? 1f : demoSpeed));
                    break;

                case FightState.Fallen:
                    if (StateTime >= fallenDuration) StartTraining();
                    break;

                case FightState.Training:
                    if (training != null && training.IsCompleted && StateTime >= minTrainingDuration) FinishTraining();
                    break;
            }

            AgePopups(Time.unscaledDeltaTime);
            Render();
        }

        private void RunSimulation(float elapsed)
        {
            const float dt = CombatSim.FixedDeltaTime;
            accumulator = Mathf.Min(accumulator + elapsed, 0.25f); // jamais plus de 15 pas d'un coup (après une pause)

            while (accumulator >= dt)
            {
                accumulator -= dt;
                if (hitstop > 0f)
                {
                    hitstop -= dt; // micro-pause à l'impact : le combat s'arrête une fraction de seconde
                    continue;
                }

                HeroCommand heroCommand = pilot.Decide(Sim, dt);
                BossAction bossCommand = adaptiveBoss ? BossBrain.Decide(Sim, dt) : ruleBoss.Decide(Sim, dt);
                recorder.Record(Sim, heroCommand, dt);
                Sim.Step(dt, heroCommand, bossCommand);
                HandleEvents();

                if (Sim.IsOver)
                {
                    OnFightOver();
                    return;
                }
            }
        }

        // ==================================================================
        //  Fin de combat, entraînement, nouveau cycle
        // ==================================================================
        private void OnFightOver()
        {
            lastFightBossDown = Sim.Winner == Side.Hero;
            if (Sim.Winner == Side.Hero)
            {
                Memory.State.bossDefeats++;
                Banner = "Le Roi Démon s'effondre…";
                SubBanner = $"Victoire en {Sim.Time:0} secondes.";
            }
            else if (Sim.Winner == Side.Boss)
            {
                Memory.State.heroDefeats++;
                Banner = "Vous êtes tombé…";
                SubBanner = "Le cycle recommence.";
            }
            else
            {
                Banner = "Le temps est écoulé.";
                SubBanner = "Le cycle recommence.";
            }
            Enter(FightState.Fallen);
        }

        private void StartTraining()
        {
            int observed = recorder.Samples.Count;
            Memory.Memory.AddRange(recorder.Samples);
            Memory.Memory.KeepLast(PlayerTraining.MemoryLimit);

            // Le Roi Démon s'entraîne sur une COPIE de son cerveau, en arrière-plan : le jeu ne se fige pas.
            PlayerModel copy = Memory.Model.Clone();
            var snapshot = new SampleSet();
            snapshot.AddRange(Memory.Memory);
            SampleSet rehearsal = Memory.Rehearsal;
            int seed = Environment.TickCount;
            training = Task.Run(() =>
            {
                PlayerTraining.AdaptBetweenCycles(copy, snapshot, rehearsal, seed);
                return copy;
            });

            Banner = lastFightBossDown ? "Le Roi Démon se relève…" : "Le Roi Démon savoure sa victoire…";
            SubBanner = adaptiveBoss
                ? $"Il étudie vos {observed} dernières actions ({Memory.Memory.Count} en tout)."
                : "(Roi Démon à règles fixes : il n'apprend rien.)";
            Enter(FightState.Training);
        }

        private void FinishTraining()
        {
            if (training.Status == TaskStatus.RanToCompletion && adaptiveBoss) Memory.Model = training.Result;
            else if (training.Exception != null) Debug.LogWarning("[Maou-Sama] Entraînement échoué : " + training.Exception.GetBaseException().Message);
            training = null;

            if (lastFightBossDown) Memory.State.cycle++;
            Memory.Save();
            StartCycle();
        }

        /// <summary>F8 : le Roi Démon oublie tout du joueur.</summary>
        [ContextMenu("Effacer la mémoire du Roi Démon")]
        public void ForgetPlayer()
        {
            if (Memory == null) return;
            Memory.Forget();
            Debug.Log("[Maou-Sama] Mémoire du Roi Démon effacée.");
            StartCycle();
        }

        // ==================================================================
        //  Affichage
        // ==================================================================
        private void HandleEvents()
        {
            foreach (CombatEvent e in Sim.Events)
            {
                FighterView target = e.Side == Side.Hero ? heroView : bossView;
                switch (e.Type)
                {
                    case CombatEventType.Hit:
                        target.Visual.Flash(Color.white, 0.09f);
                        AddPopup(target, $"-{e.Damage}", e.Side == Side.Hero ? new Color(1f, 0.4f, 0.35f) : Color.white);
                        hitstop = e.Side == Side.Hero ? 0.09f : 0.05f;
                        cameraFit?.Shake(e.Side == Side.Hero ? 0.18f : 0.07f, 0.18f);
                        break;
                    case CombatEventType.Blocked:
                        target.Visual.Flash(new Color(1f, 0.95f, 0.5f), 0.15f);
                        AddPopup(target, "PARÉ !", new Color(1f, 0.85f, 0.3f));
                        hitstop = 0.12f;
                        cameraFit?.Shake(0.12f, 0.15f);
                        break;
                    case CombatEventType.Dodged:
                        AddPopup(target, "esquive", new Color(0.6f, 0.85f, 1f));
                        break;
                    case CombatEventType.Died:
                        cameraFit?.Shake(0.35f, 0.5f);
                        break;
                    case CombatEventType.ProjectileFired:
                        CreateProjectileView(e.ProjectileId, e.Side);
                        break;
                    case CombatEventType.ProjectileGone:
                        if (projectileViews.TryGetValue(e.ProjectileId, out GameObject view)) Destroy(view);
                        projectileViews.Remove(e.ProjectileId);
                        break;
                }
            }
        }

        private void Render()
        {
            if (Sim == null) return;
            heroView?.Sync(Sim.Hero, Sim.Hero.X);
            bossView?.Sync(Sim.Boss, Sim.Boss.X);

            foreach (ProjectileState p in Sim.Projectiles)
            {
                if (!projectileViews.TryGetValue(p.Id, out GameObject view)) continue;
                Vector3 position = view.transform.position;
                position.x = p.X;
                view.transform.position = position;
                view.transform.Rotate(0f, 0f, 360f * Time.deltaTime);
            }
        }

        private void CreateProjectileView(int id, Side owner)
        {
            ProjectileState state = Sim.Projectiles.Find(p => p.Id == id);
            if (state == null) return;

            var go = new GameObject(owner == Side.Hero ? "Sort du héros" : "Sort du Roi Démon");
            float y = owner == Side.Hero ? heroView.transform.position.y + 0.15f : 1.2f;
            go.transform.position = new Vector3(state.X, y, 0f);
            go.transform.localScale = Vector3.one * state.HalfSize * 2f;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = projectileSprite;
            if (spriteMaterial != null) renderer.sharedMaterial = spriteMaterial;
            renderer.color = owner == Side.Hero ? new Color(0.6f, 0.5f, 1f) : new Color(0.85f, 0.15f, 0.35f);
            renderer.sortingOrder = 5;
            projectileViews[id] = go;
        }

        private void ClearProjectiles()
        {
            foreach (GameObject view in projectileViews.Values)
                if (view != null) Destroy(view);
            projectileViews.Clear();
        }

        private void AddPopup(FighterView view, string text, Color color)
        {
            float top = view.Visual.Body != null ? view.Visual.Body.bounds.max.y : view.transform.position.y + 1f;
            Popups.Add(new Popup { World = new Vector3(view.transform.position.x, top + 0.3f, 0f), Text = text, Color = color });
        }

        private void AgePopups(float dt)
        {
            for (int i = Popups.Count - 1; i >= 0; i--)
            {
                Popup p = Popups[i];
                p.Age += dt;
                p.World.y += dt * 1.2f;
                if (p.Age > 0.9f) Popups.RemoveAt(i);
                else Popups[i] = p;
            }
        }

        private void Enter(FightState state)
        {
            State = state;
            StateTime = 0f;
        }

        private void OnApplicationQuit()
        {
            Memory?.Save();
        }
    }
}
