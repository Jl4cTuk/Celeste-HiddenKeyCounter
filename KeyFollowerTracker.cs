using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MonoMod.Utils;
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
            On.Monocle.Entity.Render += onEntityRender;
        }

        public static void Unload() {
            On.Celeste.Key.Added -= onKeyAdded;
            On.Celeste.Key.Update -= onKeyUpdate;
            On.Monocle.Entity.Render -= onEntityRender;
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

            key.Visible = false;

            DynData<Key> data = new DynData<Key>(key);
            Sprite sprite = data.Get<Sprite>("sprite");
            if (sprite != null) {
                sprite.Visible = false;
            }

            VertexLight light = data.Get<VertexLight>("light");
            if (light != null) {
                light.Visible = false;
            }

            ParticleEmitter shimmer = data.Get<ParticleEmitter>("shimmerParticles");
            if (shimmer != null) {
                shimmer.Active = false;
            }
        }

        private static void showKey(Key key) {
            key.Visible = true;

            DynData<Key> data = new DynData<Key>(key);
            Sprite sprite = data.Get<Sprite>("sprite");
            if (sprite != null) {
                sprite.Visible = true;
            }

            VertexLight light = data.Get<VertexLight>("light");
            if (light != null) {
                light.Visible = true;
            }

            ParticleEmitter shimmer = data.Get<ParticleEmitter>("shimmerParticles");
            if (shimmer != null) {
                shimmer.Active = true;
            }
        }

        private static void onKeyUpdate(On.Celeste.Key.orig_Update orig, Key self) {
            orig(self);

            if (ModEnabled && KeyStates.TryGetValue(self, out KeyState state) && state.Counted) {
                hideKey(self);
            }
        }

        private static void onEntityRender(On.Monocle.Entity.orig_Render orig, Entity self) {
            if (!ModEnabled) {
                orig(self);
                return;
            }

            if (self is Key key && KeyStates.TryGetValue(key, out KeyState state) && state.Counted) {
                return;
            }

            orig(self);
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
            return new DynData<Key>(key).Get<Follower>("follower");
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
