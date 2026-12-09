using System.Collections.Generic;
using System.Windows.Input;

namespace DS4EmulatorConfig
{
    /// <summary>Key names understood by the native emulator (KeyNameToKeyCode in DS4Emulator.h).</summary>
    public static class KeyNames
    {
        public const string None = "NONE";

        private static readonly Dictionary<int, string> VkToName = new Dictionary<int, string>
        {
            [0x1B] = "ESCAPE",
            [0x70] = "F1", [0x71] = "F2", [0x72] = "F3", [0x73] = "F4", [0x74] = "F5", [0x75] = "F6",
            [0x76] = "F7", [0x77] = "F8", [0x78] = "F9", [0x79] = "F10", [0x7A] = "F11", [0x7B] = "F12",
            [192] = "~", [189] = "-", [187] = "=",
            [0x09] = "TAB", [0x14] = "CAPS-LOCK",
            [0x10] = "SHIFT", [0xA0] = "SHIFT", [0xA1] = "SHIFT",
            [0x11] = "CTRL", [0xA2] = "CTRL", [0xA3] = "CTRL",
            [0x12] = "ALT", [0xA4] = "ALT", [0xA5] = "ALT",
            [0x5B] = "WIN", [0x5C] = "WIN",
            [0x20] = "SPACE", [0x0D] = "ENTER", [0x08] = "BACKSPACE",
            [219] = "[", [221] = "]", [186] = ":", [222] = "APOSTROPHE", [220] = "\\",
            [188] = "<", [190] = ">", [191] = "?",
            [0x2C] = "PRINTSCREEN", [0x91] = "SCROLL-LOCK", [0x13] = "PAUSE",
            [0x2D] = "INSERT", [0x24] = "HOME", [0x2E] = "DELETE", [0x23] = "END",
            [0x21] = "PAGE-UP", [0x22] = "PAGE-DOWN",
            [0x26] = "UP", [0x28] = "DOWN", [0x25] = "LEFT", [0x27] = "RIGHT",
            [0x90] = "NUM-LOCK",
            [0x6F] = "NUMPAD-DIVIDE", [0x6A] = "NUMPAD-MULTIPLY", [0x6D] = "NUMPAD-MINUS",
            [0x6B] = "NUMPAD-PLUS", [0x6E] = "NUMPAD-DEL",
        };

        static KeyNames()
        {
            for (int c = '0'; c <= '9'; c++) VkToName[c] = ((char)c).ToString();
            for (int c = 'A'; c <= 'Z'; c++) VkToName[c] = ((char)c).ToString();
            for (int n = 0; n <= 9; n++) VkToName[0x60 + n] = "NUMPAD" + n;
        }

        public static string FromKey(Key key)
        {
            int vk = KeyInterop.VirtualKeyFromKey(key);
            return VkToName.TryGetValue(vk, out string name) ? name : null;
        }

        public static string FromMouse(MouseButton button)
        {
            switch (button)
            {
                case MouseButton.Left: return "MOUSE-LEFT-BTN";
                case MouseButton.Right: return "MOUSE-RIGHT-BTN";
                case MouseButton.Middle: return "MOUSE-MIDDLE-BTN";
                case MouseButton.XButton1: return "MOUSE-SIDE1-BTN";
                case MouseButton.XButton2: return "MOUSE-SIDE2-BTN";
                default: return null;
            }
        }

        /// <summary>Friendly label shown in the UI for a key name.</summary>
        public static string Display(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "—";
            switch (name.ToUpperInvariant())
            {
                case "NONE": return "—";
                case "MOUSE-LEFT-BTN": return "Mouse esquerdo";
                case "MOUSE-RIGHT-BTN": return "Mouse direito";
                case "MOUSE-MIDDLE-BTN": return "Mouse meio";
                case "MOUSE-SIDE1-BTN": return "Mouse lateral 1 (M4)";
                case "MOUSE-SIDE2-BTN": return "Mouse lateral 2 (M5)";
                case "SPACE": return "Espaço";
                case "APOSTROPHE": return "'";
                default: return name.ToUpperInvariant();
            }
        }
    }
}
