using Celeste.Mod;

namespace Celeste.Mod.HiddenKeyCounter {
    public enum KeyCounterVisibility {
        Auto,
        Always
    }

    public class HiddenKeyCounterSettings : EverestModuleSettings {
        public bool Enabled { get; set; } = true;
        public KeyCounterVisibility CounterVisibility { get; set; } = KeyCounterVisibility.Auto;
    }
}
