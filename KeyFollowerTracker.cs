using System;
using System.Runtime.CompilerServices;
using Celeste;
using Monocle;
using MonoMod.Utils;

namespace Celeste.Mod.HiddenKeyCounter {
    internal static class KeyFollowerTracker {
        private class KeyState {
            public bool Hidden;
        }

        private static readonly ConditionalWeakTable<Key, KeyState> KeyStates = new();
        private static bool ModEnabled => HiddenKeyCounterModule.Settings.Enabled;
        private static bool lastEnabled;

        public static void Load() {
            On.Celeste.Key.Added += onKeyAdded;
            On.Celeste.Key.Update += onKeyUpdate;
            On.Monocle.Entity.Render += onEntityRender;
            On.Celeste.Level.Begin += onLevelBegin;
            On.Celeste.Level.Update += onLevelUpdate;
        }

        public static void Unload() {
            On.Celeste.Key.Added -= onKeyAdded;
            On.Celeste.Key.Update -= onKeyUpdate;
            On.Monocle.Entity.Render -= onEntityRender;
            On.Celeste.Level.Begin -= onLevelBegin;
            On.Celeste.Level.Update -= onLevelUpdate;
            // ConditionalWeakTable has no guarantee about enumeration, so just let GC clean it.
            RevealKeysInScene();
        }

        private static void onLevelBegin(On.Celeste.Level.orig_Begin orig, Level self) {
            orig(self);

            lastEnabled = ModEnabled;
            if (ModEnabled) {
                EnsureKeysHidden(self);
            } else {
                RevealKeys(self);
            }
        }

        private static void onLevelUpdate(On.Celeste.Level.orig_Update orig, Level self) {
            orig(self);

            bool enabled = ModEnabled;
            if (enabled != lastEnabled) {
                lastEnabled = enabled;

                if (enabled) {
                    EnsureKeysHidden(self);
                } else {
                    RevealKeys(self);
                }
            }
        }

        private static void onKeyAdded(On.Celeste.Key.orig_Added orig, Key self, Scene scene) {
            orig(self, scene);
            Attach(self);
        }

        private static void Attach(Key key) {
            Follower follower = getFollower(key);
            if (follower == null) {
                return;
            }

            if (!KeyStates.TryGetValue(key, out _)) {
                KeyStates.Add(key, new KeyState());

                follower.OnGainLeader = (Action) Delegate.Combine(follower.OnGainLeader, (Action) (() => onKeyGained(key)));
                follower.OnLoseLeader = (Action) Delegate.Combine(follower.OnLoseLeader, (Action) (() => onKeyLost(key)));
            }

            if (follower.HasLeader) {
                onKeyGained(key);
            } else {
                showKey(key);
            }
        }

        internal static void EnsureKeysHidden(Level level) {
            if (!ModEnabled) {
                RevealKeys(level);
                return;
            }

            Player player = level?.Tracker.GetEntity<Player>();
            if (player?.Leader?.Followers == null) {
                return;
            }

            foreach (Follower follower in player.Leader.Followers) {
                if (follower.Entity is Key key) {
                    Attach(key);
                }
            }
        }

        private static void onKeyGained(Key key) {
            if (!KeyStates.TryGetValue(key, out KeyState state)) {
                return;
            }

            state.Hidden = ModEnabled;
            if (state.Hidden) {
                hideKey(key);
            } else {
                showKey(key);
            }
        }

        private static void onKeyLost(Key key) {
            if (!KeyStates.TryGetValue(key, out KeyState state)) {
                return;
            }

            state.Hidden = false;
            showKey(key);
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

            if (!ModEnabled) {
                return;
            }

            if (KeyStates.TryGetValue(self, out KeyState state) && state.Hidden) {
                hideKey(self); // ensure hidden after room transitions or other visibility toggles
            }
        }

        private static void onEntityRender(On.Monocle.Entity.orig_Render orig, Entity self) {
            if (!ModEnabled) {
                orig(self);
                return;
            }

            if (self is Key key && KeyStates.TryGetValue(key, out KeyState state) && state.Hidden) {
                return; // skip rendering collected keys to avoid flashes between rooms
            }

            orig(self);
        }

        private static Follower getFollower(Key key) {
            DynData<Key> data = new DynData<Key>(key);
            return data.Get<Follower>("follower");
        }

        internal static void RevealKeys(Level level) {
            if (level == null) {
                return;
            }

            // reveal keys following the player
            Player player = level.Tracker.GetEntity<Player>();
            if (player?.Leader?.Followers != null) {
                foreach (Follower follower in player.Leader.Followers) {
                    if (follower.Entity is Key key) {
                        showKey(key);
                        if (KeyStates.TryGetValue(key, out KeyState state)) {
                            state.Hidden = false;
                        }
                    }
                }
            }

            // reveal any keys present in the level (tracker may not track Key by default)
            if (level.Tracker.Entities.TryGetValue(typeof(Key), out System.Collections.Generic.List<Entity> list)) {
                foreach (Entity entity in list) {
                    if (entity is Key key) {
                        showKey(key);
                        if (KeyStates.TryGetValue(key, out KeyState state)) {
                            state.Hidden = false;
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
