#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
using System.Collections.Generic;
using UnityEngine;

namespace ZhukovskyGames.DebugBridge {
    /// <summary>
    /// Mouse and keyboard state that the bridge drives frame by frame.
    /// Press and release are scheduled for a frame number, so a "down" is seen for exactly one frame
    /// by every Update in that frame, the same way the legacy Input manager behaves.
    /// </summary>
    internal static class VirtualInput {
        private sealed class ButtonState {
            public int PressFrame = -1;
            public int ReleaseFrame = -1;
        }

        public static bool Active;

        /// <summary>Unity screen coordinates: origin at the bottom left.</summary>
        public static Vector2 MousePosition;

        private static readonly ButtonState[] Mouse = { new(), new(), new() };
        private static readonly Dictionary<KeyCode, ButtonState> Keys = new();
        private static int _scrollFrame = -1;
        private static Vector2 _scroll;

        private static int Now => Time.frameCount;

        public static void Reset() {
            Active = false;
            MousePosition = Vector2.zero;
            foreach (ButtonState state in Mouse) {
                state.PressFrame = state.ReleaseFrame = -1;
            }

            Keys.Clear();
            _scrollFrame = -1;
            _scroll = Vector2.zero;
        }

        public static void PressMouse(int button, int frame) {
            Mouse[button].PressFrame = frame;
        }

        public static void ReleaseMouse(int button, int frame) {
            Mouse[button].ReleaseFrame = frame;
        }

        public static void PressKey(KeyCode key, int frame) {
            if (!Keys.TryGetValue(key, out ButtonState state)) {
                state = new ButtonState();
                Keys[key] = state;
            }

            state.PressFrame = frame;
        }

        public static void ReleaseKey(KeyCode key, int frame) {
            if (Keys.TryGetValue(key, out ButtonState state)) {
                state.ReleaseFrame = frame;
            }
        }

        public static void Scroll(Vector2 delta, int frame) {
            _scroll = delta;
            _scrollFrame = frame;
        }

        public static Vector2 ScrollDelta => Now == _scrollFrame ? _scroll : Vector2.zero;

        public static bool GetMouseButtonDown(int button) => IsValid(button) && IsDown(Mouse[button]);
        public static bool GetMouseButton(int button) => IsValid(button) && IsHeld(Mouse[button]);
        public static bool GetMouseButtonUp(int button) => IsValid(button) && IsUp(Mouse[button]);

        public static bool GetKeyDown(KeyCode key) => Keys.TryGetValue(key, out ButtonState s) && IsDown(s);
        public static bool GetKey(KeyCode key) => Keys.TryGetValue(key, out ButtonState s) && IsHeld(s);
        public static bool GetKeyUp(KeyCode key) => Keys.TryGetValue(key, out ButtonState s) && IsUp(s);

        public static float GetAxis(string axisName) {
            // The legacy input manager reports about 0.1 per wheel notch on this axis.
            return axisName == "Mouse ScrollWheel" ? ScrollDelta.y * 0.1f : 0f;
        }

        private static bool IsValid(int button) => button >= 0 && button < Mouse.Length;

        private static bool IsDown(ButtonState s) => s.PressFrame >= 0 && Now == s.PressFrame;
        private static bool IsUp(ButtonState s) => s.ReleaseFrame > s.PressFrame && Now == s.ReleaseFrame;

        private static bool IsHeld(ButtonState s) {
            int now = Now;
            return s.PressFrame >= 0 && now >= s.PressFrame && (s.ReleaseFrame <= s.PressFrame || now < s.ReleaseFrame);
        }
    }
}
#endif
