using MaouSama.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MaouSama.Hero
{
    /// <summary>
    /// Les commandes du héros (Input System), clavier et manette :
    ///   Déplacement : A / D, flèches, stick gauche, croix
    ///   Coup        : J  ou  bouton Ouest (X sur Xbox, □ sur PlayStation)
    ///   Dash        : K  ou  bouton Sud   (A sur Xbox, ✕ sur PlayStation)
    ///   Sort        : L  ou  bouton Nord  (Y sur Xbox, △ sur PlayStation)
    ///
    /// Les attaques sont "mémorisées" un court instant (0,15 s) : si on appuie un poil trop tôt,
    /// l'attaque part dès que c'est possible. Le combat avance à 60 pas fixes par seconde,
    /// indépendamment des images affichées : cette mémoire évite aussi de rater un appui entre deux pas.
    /// </summary>
    public sealed class HeroInput : MonoBehaviour, IHeroPilot
    {
        private const float BufferTime = 0.15f;

        private InputAction move;
        private InputAction strike;
        private InputAction dash;
        private InputAction spell;

        private HeroAction buffered = HeroAction.Idle;
        private float bufferTimer;

        /// <summary>-1 (gauche) à +1 (droite).</summary>
        public float Move => move.ReadValue<float>();

        private void Awake()
        {
            move = new InputAction("Déplacement", InputActionType.Value);
            move.AddCompositeBinding("1DAxis").With("negative", "<Keyboard>/a").With("positive", "<Keyboard>/d");
            move.AddCompositeBinding("1DAxis").With("negative", "<Keyboard>/q").With("positive", "<Keyboard>/d");
            move.AddCompositeBinding("1DAxis").With("negative", "<Keyboard>/leftArrow").With("positive", "<Keyboard>/rightArrow");
            move.AddCompositeBinding("1DAxis").With("negative", "<Gamepad>/dpad/left").With("positive", "<Gamepad>/dpad/right");
            move.AddBinding("<Gamepad>/leftStick/x");

            strike = Button("Coup", "<Keyboard>/j", "<Gamepad>/buttonWest");
            dash = Button("Dash", "<Keyboard>/k", "<Gamepad>/buttonSouth");
            spell = Button("Sort", "<Keyboard>/l", "<Gamepad>/buttonNorth");
        }

        private static InputAction Button(string name, string key, string pad)
        {
            var action = new InputAction(name, InputActionType.Button);
            action.AddBinding(key);
            action.AddBinding(pad);
            return action;
        }

        private void OnEnable()
        {
            move.Enable();
            strike.Enable();
            dash.Enable();
            spell.Enable();
        }

        private void OnDisable()
        {
            move.Disable();
            strike.Disable();
            dash.Disable();
            spell.Disable();
        }

        private void OnDestroy()
        {
            move.Dispose();
            strike.Dispose();
            dash.Dispose();
            spell.Dispose();
        }

        private void Update()
        {
            if (strike.WasPressedThisFrame()) Buffer(HeroAction.Strike);
            if (dash.WasPressedThisFrame()) Buffer(HeroAction.Dash);
            if (spell.WasPressedThisFrame()) Buffer(HeroAction.Spell);
            if (bufferTimer > 0f)
            {
                bufferTimer -= Time.unscaledDeltaTime;
                if (bufferTimer <= 0f) buffered = HeroAction.Idle;
            }
        }

        private void Buffer(HeroAction action)
        {
            buffered = action;
            bufferTimer = BufferTime;
        }

        /// <summary>L'ordre du joueur pour ce pas de simulation (IHeroPilot).</summary>
        public HeroCommand Decide(CombatSim sim, float dt)
        {
            float axis = Move;
            int direction = Mathf.Abs(axis) > 0.3f ? (axis < 0 ? -1 : 1) : 0;

            if (buffered != HeroAction.Idle && sim.Hero.CanAct && ObservationRecorder.Effective(sim.Hero, buffered) == buffered)
            {
                HeroAction action = buffered;
                buffered = HeroAction.Idle;
                bufferTimer = 0f;
                return new HeroCommand(action, direction);
            }

            if (direction < 0) return new HeroCommand(HeroAction.MoveLeft);
            if (direction > 0) return new HeroCommand(HeroAction.MoveRight);
            return new HeroCommand(HeroAction.Idle);
        }
    }
}
