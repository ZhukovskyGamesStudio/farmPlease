#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
#define DEBUG_BRIDGE_ENABLED
#endif

using UnityEngine;

namespace ZhukovskyGames.DebugBridge {
    /// <summary>
    /// Drop-in replacement for the legacy <see cref="Input"/> calls a game makes itself.
    /// While the bridge is active it answers from the virtual input the bridge drives;
    /// otherwise, and always in release builds, it forwards straight to <see cref="Input"/>.
    /// Replace <c>Input.mousePosition</c> with <c>BridgeInput.mousePosition</c> and so on.
    /// uGUI clicks need no changes: the bridge feeds the EventSystem directly.
    /// </summary>
    public static class BridgeInput {
#if DEBUG_BRIDGE_ENABLED
        private static bool Virtual => VirtualInput.Active;

        public static Vector3 mousePosition => Virtual ? (Vector3)VirtualInput.MousePosition : Input.mousePosition;
        public static Vector2 mouseScrollDelta => Virtual ? VirtualInput.ScrollDelta : Input.mouseScrollDelta;

        public static bool GetKeyDown(KeyCode key) => Virtual ? VirtualInput.GetKeyDown(key) : Input.GetKeyDown(key);
        public static bool GetKey(KeyCode key) => Virtual ? VirtualInput.GetKey(key) : Input.GetKey(key);
        public static bool GetKeyUp(KeyCode key) => Virtual ? VirtualInput.GetKeyUp(key) : Input.GetKeyUp(key);

        public static bool GetMouseButtonDown(int button) => Virtual ? VirtualInput.GetMouseButtonDown(button) : Input.GetMouseButtonDown(button);
        public static bool GetMouseButton(int button) => Virtual ? VirtualInput.GetMouseButton(button) : Input.GetMouseButton(button);
        public static bool GetMouseButtonUp(int button) => Virtual ? VirtualInput.GetMouseButtonUp(button) : Input.GetMouseButtonUp(button);

        public static float GetAxis(string axisName) => Virtual ? VirtualInput.GetAxis(axisName) : Input.GetAxis(axisName);
#else
        public static Vector3 mousePosition => Input.mousePosition;
        public static Vector2 mouseScrollDelta => Input.mouseScrollDelta;

        public static bool GetKeyDown(KeyCode key) => Input.GetKeyDown(key);
        public static bool GetKey(KeyCode key) => Input.GetKey(key);
        public static bool GetKeyUp(KeyCode key) => Input.GetKeyUp(key);

        public static bool GetMouseButtonDown(int button) => Input.GetMouseButtonDown(button);
        public static bool GetMouseButton(int button) => Input.GetMouseButton(button);
        public static bool GetMouseButtonUp(int button) => Input.GetMouseButtonUp(button);

        public static float GetAxis(string axisName) => Input.GetAxis(axisName);
#endif
    }
}
