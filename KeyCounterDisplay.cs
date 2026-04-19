using Microsoft.Xna.Framework;
using Monocle;

namespace Celeste.Mod.HiddenKeyCounter {
    [Tracked(false)]
    internal sealed class KeyCounterDisplay : Entity {
        private const float IconScale = 0.7f;
        private const float IconWidth = 60f;
        private const float NumberUpdateDelay = 0.4f;
        private const float RepeatUpdateDelay = 0.3f;
        private const float AfterUpdateDelay = 2f;
        private const float LerpInSpeed = 1.2f;
        private const float LerpOutSpeed = 2f;

        private static readonly Color FlashColor = Calc.HexToColor("FFCC66");

        private readonly MTexture bg = GFX.Gui["strawberryCountBG"];
        private readonly MTexture icon = GFX.Gui["HiddenKeyCounter/f0"];
        private readonly MTexture x = GFX.Gui["x"];

        public float DrawLerp { get; private set; }

        private int displayedKeys;
        private float keysUpdateTimer;
        private float keysWaitTimer;
        private float flashTimer;
        private Wiggler wiggler;

        public KeyCounterDisplay() {
            Y = 96f;
            Depth = -101;
            Tag = Tags.HUD | Tags.Global | Tags.PauseUpdate | Tags.TransitionUpdate;
            Add(wiggler = Wiggler.Create(0.5f, 3f));
            wiggler.UseRawDeltaTime = true;
            wiggler.StartZero = true;
        }

        public override void Awake(Scene scene) {
            base.Awake(scene);
            displayedKeys = HiddenKeyCounterModule.Session.KeysHeld;
        }

        public override void Update() {
            base.Update();

            Level level = Scene as Level;
            HiddenKeyCounterSettings settings = HiddenKeyCounterModule.Settings;
            int targetKeys = HiddenKeyCounterModule.Session.KeysHeld;

            if (targetKeys > displayedKeys && keysUpdateTimer <= 0f) {
                keysUpdateTimer = NumberUpdateDelay;
            } else if (targetKeys < displayedKeys) {
                displayedKeys = targetKeys;
                keysUpdateTimer = 0f;
                keysWaitTimer = AfterUpdateDelay;
                flashTimer = 0.5f;
                wiggler.Start();
            }

            bool shouldShow = targetKeys > displayedKeys
                || keysUpdateTimer > 0f
                || keysWaitTimer > 0f
                || settings.CounterVisibility == KeyCounterVisibility.Always
                || (level != null && level.Paused && level.PauseMainMenuOpen);

            DrawLerp = Calc.Approach(DrawLerp, shouldShow ? 1f : 0f, (shouldShow ? LerpInSpeed : LerpOutSpeed) * Engine.RawDeltaTime);

            if (keysWaitTimer > 0f) {
                keysWaitTimer -= Engine.RawDeltaTime;
            }

            if (flashTimer > 0f) {
                flashTimer -= Engine.RawDeltaTime;
            }

            if (keysUpdateTimer > 0f && DrawLerp >= 1f) {
                keysUpdateTimer -= Engine.RawDeltaTime;
                if (keysUpdateTimer <= 0f) {
                    if (displayedKeys < targetKeys) {
                        displayedKeys++;
                        flashTimer = 0.5f;
                        keysWaitTimer = AfterUpdateDelay;
                        wiggler.Start();
                    }

                    if (displayedKeys < targetKeys) {
                        keysUpdateTimer = RepeatUpdateDelay;
                    }
                }
            }

            if (Visible) {
                float targetY = 96f;

                if (level != null && !level.TimerHidden) {
                    if (Settings.Instance.SpeedrunClock == SpeedrunType.Chapter) {
                        targetY += 58f;
                    } else if (Settings.Instance.SpeedrunClock == SpeedrunType.File) {
                        targetY += 78f;
                    }
                }

                TotalStrawberriesDisplay strawberryDisplay = Scene.Entities.FindFirst<TotalStrawberriesDisplay>();
                if (strawberryDisplay != null && strawberryDisplay.DrawLerp > 0f) {
                    targetY += 78f;
                }

                Y = Calc.Approach(Y, targetY, Engine.DeltaTime * 800f);
            }

            Visible = DrawLerp > 0f;
        }

        public override void Render() {
            string text = displayedKeys.ToString();
            float textWidth = ActiveFont.Measure(text).X;
            Vector2 position = Vector2.Lerp(new Vector2(-bg.Width, Y), new Vector2(32f, Y), Ease.CubeOut(DrawLerp)).Round();
            float totalWidth = IconWidth + x.Width + 2f + textWidth;

            bg.DrawJustified(position + new Vector2(-96f, 12f), new Vector2(0f, 0.5f));

            Color color = Color.White;
            if (flashTimer > 0f && Scene != null && Scene.BetweenRawInterval(0.05f)) {
                color = FlashColor;
            }

            icon.DrawCentered(position + new Vector2(IconWidth * 0.5f, 0f), Color.White, IconScale);
            x.DrawCentered(position + new Vector2(IconWidth + x.Width * 0.5f, 2f), color, 1f);

            Vector2 textPosition = position + new Vector2(totalWidth - textWidth * 0.5f, wiggler.Value * 18f);
            ActiveFont.DrawOutline(text, textPosition, new Vector2(0.5f, 0.5f), Vector2.One, color, 2f, Color.Black);
        }

        internal void Pulse(float seconds) {
            flashTimer = System.Math.Max(flashTimer, seconds);
            keysWaitTimer = System.Math.Max(keysWaitTimer, seconds);
            wiggler.Start();
        }

        internal void HideInstant() {
            DrawLerp = 0f;
            keysUpdateTimer = 0f;
            keysWaitTimer = 0f;
            flashTimer = 0f;
            displayedKeys = HiddenKeyCounterModule.Session.KeysHeld;
            Visible = false;
        }
    }
}
