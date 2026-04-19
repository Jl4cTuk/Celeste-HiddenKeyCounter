using System.Collections.Generic;
using Monocle;

namespace Celeste.Mod.HiddenKeyCounter {
    internal static class KeyCounterHud {
        private static bool lastEnabled;

        public static void Load() {
            On.Celeste.Level.Begin += onLevelBegin;
            On.Celeste.Level.Update += onLevelUpdate;
        }

        public static void Unload() {
            On.Celeste.Level.Begin -= onLevelBegin;
            On.Celeste.Level.Update -= onLevelUpdate;
        }

        private static void onLevelBegin(On.Celeste.Level.orig_Begin orig, Level self) {
            orig(self);

            lastEnabled = HiddenKeyCounterModule.Settings.Enabled;
            KeyFollowerTracker.RecountFromLevel(self);

            KeyCounterDisplay display = ensureDisplay(self);
            if (display != null && HiddenKeyCounterModule.Settings.CounterVisibility == KeyCounterVisibility.Auto && HiddenKeyCounterModule.Session.KeysHeld <= 0) {
                display.HideInstant();
            }
        }

        private static void onLevelUpdate(On.Celeste.Level.orig_Update orig, Level self) {
            orig(self);

            bool enabled = HiddenKeyCounterModule.Settings.Enabled;
            if (enabled != lastEnabled) {
                lastEnabled = enabled;

                if (enabled) {
                    KeyFollowerTracker.RecountFromLevel(self);
                } else {
                    HiddenKeyCounterModule.Session.KeysHeld = 0;
                    KeyFollowerTracker.RevealKeys(self);
                }
            }

            if (enabled && KeyFollowerTracker.NeedsRecountAfterDeath && !self.Paused) {
                Player player = self.Tracker.GetEntity<Player>();
                if (player != null && !player.Dead) {
                    KeyFollowerTracker.NeedsRecountAfterDeath = false;
                    KeyFollowerTracker.RecountFromLevel(self);
                }
            }

            ensureDisplay(self);
        }

        public static void RefreshInScene() {
            if (Engine.Scene is Level level) {
                ensureDisplay(level);
            }
        }

        public static void Pulse(float seconds = 2.5f) {
            if (Engine.Scene is Level level && HiddenKeyCounterModule.Settings.Enabled) {
                ensureDisplay(level)?.Pulse(seconds);
            }
        }

        private static KeyCounterDisplay ensureDisplay(Level level) {
            List<Entity> entities = level.Tracker.GetEntities<KeyCounterDisplay>();
            KeyCounterDisplay display = entities.Count > 0 ? entities[0] as KeyCounterDisplay : null;

            for (int i = 1; i < entities.Count; i++) {
                entities[i].RemoveSelf();
            }

            if (!HiddenKeyCounterModule.Settings.Enabled) {
                display?.RemoveSelf();
                return null;
            }

            if (display == null) {
                display = new KeyCounterDisplay();
                level.Add(display);
            }

            return display;
        }
    }
}
