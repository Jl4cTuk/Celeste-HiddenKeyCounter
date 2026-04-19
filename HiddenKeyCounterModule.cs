using System;

namespace Celeste.Mod.HiddenKeyCounter {
    public class HiddenKeyCounterModule : EverestModule {
        public static HiddenKeyCounterModule Instance;

        public override Type SettingsType => typeof(HiddenKeyCounterSettings);

        public HiddenKeyCounterModule() {
            Instance = this;
        }

        public override void Load() {
            KeyFollowerTracker.Load();
        }

        public override void Unload() {
            KeyFollowerTracker.Unload();
        }

        internal static HiddenKeyCounterSettings Settings => (HiddenKeyCounterSettings) Instance._Settings;
    }
}
