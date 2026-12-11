using UnityEngine;
using UnityEngine.UI;

namespace Expeditions {
    /// <summary>
    /// Draws a dialog above the farm HUD. ProfileView keeps its own canvas at order 100 so the coin count shows over
    /// the old shop dialogs; the new full-screen windows must cover it. The admin panel stays above at 32000.
    /// The sorting is set on enable: an override set while the object is inactive does not always stick.
    /// </summary>
    [DisallowMultipleComponent]
    public class AboveHud : MonoBehaviour {
        public const int ORDER = 200;

        private void OnEnable() {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) {
                canvas = gameObject.AddComponent<Canvas>();
            }

            canvas.overrideSorting = true;
            canvas.sortingOrder = ORDER;
            if (GetComponent<GraphicRaycaster>() == null) {
                gameObject.AddComponent<GraphicRaycaster>();
            }
        }
    }
}
