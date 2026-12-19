using System;
using System.Linq;
using System.Windows.Input;

namespace HandyScreenshot.Common
{
    public readonly struct HotkeyBinding : IEquatable<HotkeyBinding>
    {
        public ModifierKeys Modifiers { get; }
        public Key Key { get; }

        public HotkeyBinding(ModifierKeys modifiers, Key key)
        {
            if (!IsValid(modifiers, key))
                throw new ArgumentException("可單按 F1–F12，或按 Ctrl／Alt／Shift／Win 加字母、數字或 F1–F12。");

            Modifiers = modifiers;
            Key = key;
        }

        public static bool IsValid(ModifierKeys modifiers, Key key) =>
            (modifiers & ~(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows)) == 0 &&
            (key is >= Key.F1 and <= Key.F12 ||
             modifiers != ModifierKeys.None &&
             (key is >= Key.A and <= Key.Z || key is >= Key.D0 and <= Key.D9));

        public static bool TryParse(string value, out HotkeyBinding binding)
        {
            binding = default;
            if (string.IsNullOrWhiteSpace(value)) return false;

            var parts = value.Split('+').Select(part => part.Trim()).ToArray();
            if (parts.Any(string.IsNullOrEmpty)) return false;

            var modifiers = ModifierKeys.None;
            foreach (var part in parts.Take(parts.Length - 1))
            {
                var modifier = part.ToLowerInvariant() switch
                {
                    "ctrl" or "control" => ModifierKeys.Control,
                    "alt" => ModifierKeys.Alt,
                    "shift" => ModifierKeys.Shift,
                    "win" or "windows" => ModifierKeys.Windows,
                    _ => ModifierKeys.None
                };
                if (modifier == ModifierKeys.None || modifiers.HasFlag(modifier)) return false;
                modifiers |= modifier;
            }

            if (!Enum.TryParse(parts[^1], true, out Key key) || !IsValid(modifiers, key))
                return false;
            binding = new HotkeyBinding(modifiers, key);
            return true;
        }

        public bool Equals(HotkeyBinding other) => Modifiers == other.Modifiers && Key == other.Key;
        public override bool Equals(object? obj) => obj is HotkeyBinding other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Modifiers, Key);

        public override string ToString()
        {
            var text = "";
            if (Modifiers.HasFlag(ModifierKeys.Control)) text += "Ctrl+";
            if (Modifiers.HasFlag(ModifierKeys.Alt)) text += "Alt+";
            if (Modifiers.HasFlag(ModifierKeys.Shift)) text += "Shift+";
            if (Modifiers.HasFlag(ModifierKeys.Windows)) text += "Win+";
            return text + Key;
        }
    }
}
