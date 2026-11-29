using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Monocle;

namespace Celeste.Mod.HiddenKeyCounter {
    internal static class KeyFollowerTracker {
        private sealed class KeyState {
            public bool Counted;
        }

        private static readonly ConditionalWeakTable<Key, KeyState> KeyStates = new();
        private static bool suppressAutoGain;

        internal static bool NeedsRecountAfterDeath { get; set; }
        private static bool ModEnabled => HiddenKeyCounterModule.Settings.Enabled;

        public static void Load() {
            On.Celeste.Key.Added += onKeyAdded;
            On.Celeste.Key.Update += onKeyUpdate;
        }

        public static void Unload() {
            On.Celeste.Key.Added -= onKeyAdded;
            On.Celeste.Key.Update -= onKeyUpdate;
            NeedsRecountAfterDeath = false;
            RevealKeysInScene();
        }

        private static void onKeyAdded(On.Celeste.Key.orig_Added orig, Key self, Scene scene) {
            orig(self, scene);
            // Scene rebuilds can re-add keys that are already following the player.
            // Avoid treating that as a fresh pickup; the level recount handles sync.
            Attach(self, countIfAlreadyFollowing: false);
        }

        private static void Attach(Key key, bool countIfAlreadyFollowing = true) {
            Follower follower = getFollower(key);
            if (follower == null) {
                return;
            }

            if (!KeyStates.TryGetValue(key, out _)) {
                KeyStates.Add(key, new KeyState());
                follower.OnGainLeader = (Action) Delegate.Combine(follower.OnGainLeader, (Action) (() => onKeyGained(key)));
                follower.OnLoseLeader = (Action) Delegate.Combine(follower.OnLoseLeader, (Action) (() => onKeyLost(key)));

                // Vanilla Key's own TransitionListener.OnOut sets Visible = true every
                // transition frame, and the key does not update during a transition.
                // This listener is registered after the vanilla one, so it runs right
                // after it and hides the counted key again before the frame is drawn.
                key.Add(new TransitionListener {
                    OnOut = _ => rehideIfCounted(key)
                });
            }

            if (countIfAlreadyFollowing && follower.HasLeader) {
                onKeyGained(key);
            }
        }

        internal static void RecountFromLevel(Level level, bool triggerPulse = false) {
            if (!ModEnabled) {
                HiddenKeyCounterModule.Session.KeysHeld = 0;
                RevealKeys(level);
                return;
            }

            suppressAutoGain = true;
            HiddenKeyCounterModule.Session.KeysHeld = 0;

            Player player = level?.Tracker.GetEntity<Player>();
            if (player?.Leader?.Followers != null) {
                foreach (Follower follower in player.Leader.Followers) {
                    if (follower.Entity is Key key) {
                        Attach(key, countIfAlreadyFollowing: false);

                        if (KeyStates.TryGetValue(key, out KeyState state)) {
                            state.Counted = false;
                        }

                        onKeyGained(key, triggerPulse, force: true);
                    }
                }
            }

            suppressAutoGain = false;
        }

        private static void onKeyGained(Key key, bool triggerPulse = true, bool force = false) {
            if (!ModEnabled) {
                showKey(key);
                return;
            }

            if ((!suppressAutoGain || force) && KeyStates.TryGetValue(key, out KeyState state)) {
                if (!state.Counted) {
                    state.Counted = true;
                    HiddenKeyCounterModule.Session.KeysHeld++;
                } else if (!force) {
                    hideKey(key);
                    KeyCounterHud.RefreshInScene();
                    return;
                }

                hideKey(key);
                KeyCounterHud.RefreshInScene();

                if (triggerPulse) {
                    KeyCounterHud.Pulse();
                }
            }
        }

        private static void onKeyLost(Key key) {
            if (!ModEnabled) {
                showKey(key);
                return;
            }

            if (!KeyStates.TryGetValue(key, out KeyState state) || !state.Counted) {
                return;
            }

            if (isPlayerDead(key)) {
                hideKey(key);
                KeyCounterHud.RefreshInScene();
                NeedsRecountAfterDeath = true;
                return;
            }

            state.Counted = false;
            if (HiddenKeyCounterModule.Session.KeysHeld > 0) {
                HiddenKeyCounterModule.Session.KeysHeld--;
            }

            showKey(key);
            KeyCounterHud.RefreshInScene();
            KeyCounterHud.Pulse();
        }

        private static void hideKey(Key key) {
            if (!ModEnabled) {
                return;
            }

            setKeyShown(key, false);
        }

        private static void showKey(Key key) {
            setKeyShown(key, true);
        }

        // Key's fields are private in vanilla; the publicized Celeste reference
        // gives direct access, so no DynData allocation per call.
        private static void setKeyShown(Key key, bool shown) {
            key.Visible = shown;

            if (key.sprite != null) {
                key.sprite.Visible = shown;
            }

            if (key.light != null) {
                key.light.Visible = shown;
            }

            if (key.shimmerParticles != null) {
                key.shimmerParticles.Active = shown;
            }
        }

        private static void rehideIfCounted(Key key) {
            if (ModEnabled && KeyStates.TryGetValue(key, out KeyState state) && state.Counted) {
                hideKey(key);
            }
        }

        // Safety net: if anything else makes a counted key visible again,
        // hide it on its next update. Only runs for Key entities.
        private static void onKeyUpdate(On.Celeste.Key.orig_Update orig, Key self) {
            orig(self);
            rehideIfCounted(self);
        }

        private static bool isPlayerDead(Key key) {
            Scene scene = key.Scene;
            Level level = scene as Level;
            if (level == null) {
                return false;
            }

            Player player = level.Tracker.GetEntity<Player>();
            return player == null || player.Dead;
        }

        private static Follower getFollower(Key key) {
            return key.follower;
        }

        internal static void RevealKeys(Level level) {
            if (level == null) {
                return;
            }

            HiddenKeyCounterModule.Session.KeysHeld = 0;
            NeedsRecountAfterDeath = false;

            Player player = level.Tracker.GetEntity<Player>();
            if (player?.Leader?.Followers != null) {
                foreach (Follower follower in player.Leader.Followers) {
                    if (follower.Entity is Key key) {
                        showKey(key);

                        if (KeyStates.TryGetValue(key, out KeyState state)) {
                            state.Counted = false;
                        }
                    }
                }
            }

            if (level.Tracker.Entities.TryGetValue(typeof(Key), out List<Entity> list)) {
                foreach (Entity entity in list) {
                    if (entity is Key key) {
                        showKey(key);

                        if (KeyStates.TryGetValue(key, out KeyState state)) {
                            state.Counted = false;
                        }
                    }
                }
            }
        }

        internal static void RevealKeysInScene() {
            if (Engine.Scene is Level level) {
                RevealKeys(level);
            }
        }
    }
}
