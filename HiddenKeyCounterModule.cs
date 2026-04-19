using System;

namespace Celeste.Mod.HiddenKeyCounter {
    public class HiddenKeyCounterModule : EverestModule {
        public static HiddenKeyCounterModule Instance;

        public override Type SessionType => typeof(HiddenKeyCounterSession);
        public override Type SettingsType => typeof(HiddenKeyCounterSettings);

        public HiddenKeyCounterModule() {
            Instance = this;
        }

        public override void Load() {
            KeyFollowerTracker.Load();
            KeyCounterHud.Load();
        }

        public override void Unload() {
            KeyFollowerTracker.Unload();
            KeyCounterHud.Unload();
        }

        internal static HiddenKeyCounterSession Session => (HiddenKeyCounterSession) Instance._Session;
        internal static HiddenKeyCounterSettings Settings => (HiddenKeyCounterSettings) Instance._Settings;
    }
}
