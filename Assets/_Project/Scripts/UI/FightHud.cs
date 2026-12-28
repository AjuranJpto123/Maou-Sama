using MaouSama.Core;
using MaouSama.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MaouSama.UI
{
    /// <summary>
    /// L'interface du combat :
    ///   - en haut : barres de vie du héros et du Roi Démon, numéro du cycle ;
    ///   - en bas à gauche : les 3 attaques du héros et leur recharge ;
    ///   - à droite : ce que le Roi Démon prévoit que vous allez faire (F1 pour masquer) et sa clairvoyance ;
    ///   - au centre : les annonces entre les combats ("Le Roi Démon se relève…").
    /// Dessinée avec OnGUI : aucune ressource à préparer, s'adapte à la taille de l'écran.
    /// </summary>
    public sealed class FightHud : MonoBehaviour
    {
        [SerializeField] private FightDirector director;
        [SerializeField] private bool showPrediction = true;

        private static readonly string[] HeroActionNames = { "attendre", "aller à gauche", "aller à droite", "coup", "dash", "sort" };
        private static readonly string[] BossActionNames = { "attendre", "s'approcher", "reculer", "coup", "sort", "parade" };

        private GUIStyle label, title, banner, subBanner, small, popup;
        private float scale;

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) showPrediction = !showPrediction;
        }

        private void OnGUI()
        {
            if (director == null || director.Sim == null) return;
            PrepareStyles();

            CombatSim sim = director.Sim;
            float w = Screen.width, pad = 18 * scale, barW = Mathf.Min(420 * scale, w * 0.36f), barH = 22 * scale;

            // --- Barres de vie ---
            DrawBar(new Rect(pad, pad + 22 * scale, barW, barH), sim.Hero.Health.Fraction, new Color(0.3f, 0.85f, 0.45f));
            GUI.Label(new Rect(pad, pad - 4 * scale, barW, 26 * scale), $"HÉROS   {sim.Hero.Health.Current} / {sim.Hero.Health.Max}", label);

            var bossBar = new Rect(w - pad - barW, pad + 22 * scale, barW, barH);
            DrawBar(bossBar, sim.Boss.Health.Fraction, new Color(0.9f, 0.2f, 0.3f), rightToLeft: true);
            GUI.Label(new Rect(bossBar.x, pad - 4 * scale, barW, 26 * scale), $"{sim.Boss.Health.Current} / {sim.Boss.Health.Max}   MAOU, LE ROI DÉMON", Right(label));

            // --- Cycle ---
            GUI.Label(new Rect(w / 2 - 200 * scale, pad - 6 * scale, 400 * scale, 34 * scale), $"CYCLE {director.Cycle}", Center(title));
            BossMemory.Progress progress = director.Memory.State;
            GUI.Label(new Rect(w / 2 - 260 * scale, pad + 26 * scale, 520 * scale, 24 * scale),
                      $"Roi Démon terrassé {progress.bossDefeats} fois  ·  héros tombé {progress.heroDefeats} fois", Center(small));

            // --- Attaques du héros ---
            float y = Screen.height - pad - 64 * scale;
            DrawCooldown(new Rect(pad, y, 110 * scale, 52 * scale), "J  ·  Coup", sim.Hero.StrikeCooldown);
            DrawCooldown(new Rect(pad + 120 * scale, y, 110 * scale, 52 * scale), "K  ·  Dash", sim.Hero.DashCooldown);
            DrawCooldown(new Rect(pad + 240 * scale, y, 110 * scale, 52 * scale), "L  ·  Sort", sim.Hero.SpellCooldown);
            string pilot = director.PilotMode == HeroPilotMode.Joueur ? "Q/A ou D, flèches  ·  manette OK" : $"DÉMO : le héros est joué par un bot ({director.PilotMode})";
            GUI.Label(new Rect(pad + 365 * scale, y + 14 * scale, 600 * scale, 24 * scale), pilot + "  ·  F1 : prédictions  ·  F8 : effacer la mémoire", small);

            // --- Ce que prévoit le Roi Démon ---
            if (showPrediction && director.IsAdaptive) DrawPrediction(new Rect(w - pad - 300 * scale, pad + 64 * scale, 300 * scale, 238 * scale));
            else if (!director.IsAdaptive)
                GUI.Label(new Rect(w - pad - 300 * scale, pad + 64 * scale, 300 * scale, 24 * scale), "Roi Démon à règles fixes (n'apprend pas)", Right(small));

            // --- Textes qui s'envolent ---
            Camera cam = Camera.main;
            if (cam != null)
            {
                foreach (Popup p in director.Popups)
                {
                    Vector3 screen = cam.WorldToScreenPoint(p.World);
                    if (screen.z < 0) continue;
                    Color c = p.Color;
                    c.a = 1f - p.Age / 0.9f;
                    popup.normal.textColor = c;
                    GUI.Label(new Rect(screen.x - 80 * scale, Screen.height - screen.y - 16 * scale, 160 * scale, 32 * scale), p.Text, popup);
                }
            }

            // --- Annonces entre les combats ---
            if (director.State != FightState.Fighting) DrawBanner();
        }

        private void DrawPrediction(Rect area)
        {
            AdaptiveBoss brain = director.BossBrain;
            Fill(area, new Color(0.05f, 0.03f, 0.08f, 0.72f));
            float s = scale, x = area.x + 12 * s, y = area.y + 8 * s, width = area.width - 24 * s;

            GUI.Label(new Rect(x, y, width, 24 * s), "Le Roi Démon pense que vous allez…", label);
            y += 28 * s;

            double[] p = brain.LastPrediction;
            int best = 0;
            for (int k = 1; k < p.Length; k++) if (p[k] > p[best]) best = k;
            for (int k = 0; k < p.Length; k++)
            {
                var row = new Rect(x, y, width, 20 * s);
                GUI.Label(new Rect(row.x, row.y - 2 * s, 120 * s, 22 * s), HeroActionNames[k], small);
                var bar = new Rect(row.x + 122 * s, row.y + 4 * s, width - 175 * s, 12 * s);
                Fill(bar, new Color(1f, 1f, 1f, 0.08f));
                Fill(new Rect(bar.x, bar.y, bar.width * (float)p[k], bar.height), k == best ? new Color(1f, 0.45f, 0.4f) : new Color(0.75f, 0.6f, 0.95f, 0.8f));
                GUI.Label(new Rect(row.xMax - 48 * s, row.y - 2 * s, 48 * s, 22 * s), $"{p[k] * 100:0}%", Right(small));
                y += 22 * s;
            }

            y += 6 * s;
            GUI.Label(new Rect(x, y, width, 22 * s), $"Sa décision : {BossActionNames[(int)brain.LastChoice]}", small);
            y += 26 * s;
            GUI.Label(new Rect(x, y, 140 * s, 22 * s), "Clairvoyance", small);
            var insight = new Rect(x + 110 * s, y + 5 * s, width - 110 * s, 11 * s);
            Fill(insight, new Color(1f, 1f, 1f, 0.08f));
            Fill(new Rect(insight.x, insight.y, insight.width * (float)brain.Insight, insight.height), new Color(0.95f, 0.75f, 0.3f));
        }

        private void DrawBanner()
        {
            float alpha = director.State == FightState.Intro ? Mathf.Clamp01(1.6f - director.StateTime) : Mathf.Clamp01(director.StateTime * 2f);
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.45f * alpha));
            var center = new Rect(0, Screen.height * 0.36f, Screen.width, 70 * scale);
            GUI.Label(center, director.Banner, banner);
            GUI.Label(new Rect(0, center.yMax, Screen.width, 40 * scale), director.SubBanner, subBanner);

            if (director.State == FightState.Training)
            {
                int dots = (int)(director.StateTime * 3) % 4;
                GUI.Label(new Rect(0, center.yMax + 40 * scale, Screen.width, 30 * scale), new string('·', dots + 1), subBanner);
            }
        }

        private void DrawCooldown(Rect r, string name, Cooldown cooldown)
        {
            bool ready = cooldown.IsReady;
            Fill(r, new Color(0.08f, 0.06f, 0.12f, 0.85f));
            Fill(new Rect(r.x, r.yMax - 6 * scale, r.width * cooldown.Progress01, 6 * scale), ready ? new Color(0.4f, 0.9f, 0.55f) : new Color(0.6f, 0.6f, 0.7f));
            GUI.Label(new Rect(r.x, r.y + 4 * scale, r.width, 22 * scale), name, Center(small));
            GUI.Label(new Rect(r.x, r.y + 22 * scale, r.width, 24 * scale), ready ? "prêt" : $"{cooldown.Remaining:0.0} s", Center(label));
        }

        private void DrawBar(Rect r, float fraction, Color color, bool rightToLeft = false)
        {
            Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0, 0, 0, 0.6f));
            Fill(r, new Color(0.15f, 0.12f, 0.18f));
            float width = r.width * Mathf.Clamp01(fraction);
            Fill(rightToLeft ? new Rect(r.xMax - width, r.y, width, r.height) : new Rect(r.x, r.y, width, r.height), color);
        }

        private static void Fill(Rect r, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void PrepareStyles()
        {
            float newScale = Mathf.Clamp(Screen.height / 900f, 0.6f, 2f);
            if (label != null && Mathf.Approximately(newScale, scale)) return;
            scale = newScale;

            label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(16 * scale), fontStyle = FontStyle.Bold };
            label.normal.textColor = Color.white;
            small = new GUIStyle(label) { fontSize = Mathf.RoundToInt(13 * scale), fontStyle = FontStyle.Normal };
            small.normal.textColor = new Color(0.85f, 0.85f, 0.9f);
            title = new GUIStyle(label) { fontSize = Mathf.RoundToInt(22 * scale) };
            title.normal.textColor = new Color(1f, 0.85f, 0.5f);
            banner = Center(new GUIStyle(label) { fontSize = Mathf.RoundToInt(44 * scale) });
            banner.normal.textColor = new Color(1f, 0.8f, 0.45f);
            subBanner = Center(new GUIStyle(small) { fontSize = Mathf.RoundToInt(20 * scale) });
            popup = Center(new GUIStyle(label) { fontSize = Mathf.RoundToInt(20 * scale) });
        }

        private static GUIStyle Center(GUIStyle style) => new GUIStyle(style) { alignment = TextAnchor.MiddleCenter };
        private static GUIStyle Right(GUIStyle style) => new GUIStyle(style) { alignment = TextAnchor.MiddleRight };
    }
}
