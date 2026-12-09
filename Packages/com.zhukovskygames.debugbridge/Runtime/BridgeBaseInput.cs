#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
using UnityEngine;
using UnityEngine.EventSystems;

namespace ZhukovskyGames.DebugBridge {
    /// <summary>
    /// Input source for uGUI input modules while the bridge is active: hover, press, click,
    /// drag and scroll all go through the regular EventSystem pipeline, fed by the virtual mouse.
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BridgeBaseInput : BaseInput {
        public override bool mousePresent => true;
        public override Vector2 mousePosition => VirtualInput.MousePosition;
        public override Vector2 mouseScrollDelta => VirtualInput.ScrollDelta;

        public override bool GetMouseButtonDown(int button) => VirtualInput.GetMouseButtonDown(button);
        public override bool GetMouseButtonUp(int button) => VirtualInput.GetMouseButtonUp(button);
        public override bool GetMouseButton(int button) => VirtualInput.GetMouseButton(button);

        public override bool touchSupported => false;
        public override int touchCount => 0;

        public override float GetAxisRaw(string axisName) => 0f;
        public override bool GetButtonDown(string buttonName) => false;
    }
}
#endif
