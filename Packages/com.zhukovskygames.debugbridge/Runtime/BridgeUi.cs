#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ZhukovskyGames.DebugBridge {
    /// <summary>
    /// Scene and UI helpers. All screen coordinates the bridge exposes are in pixels of the game window
    /// with the origin at the TOP LEFT, the same as in a screenshot.
    /// </summary>
    public static class BridgeUi {
        private static readonly Dictionary<Type, PropertyInfo> TextProperties = new();
        private static readonly Regex RichTextTags = new("<[^>]+>", RegexOptions.Compiled);

        public static Vector2 TopLeftToUnity(Vector2 p) => new(p.x, Screen.height - p.y);
        public static Vector2 UnityToTopLeft(Vector2 p) => new(p.x, Screen.height - p.y);

        /// <summary>Screen point (top left origin) of a world position seen by the given camera, or Camera.main.</summary>
        public static Vector2 WorldToScreenTopLeft(Vector3 world, Camera camera = null) {
            camera ??= Camera.main;
            Vector3 p = camera.WorldToScreenPoint(world);
            return UnityToTopLeft(p);
        }

        // ---------- paths ----------

        public static IEnumerable<GameObject> AllRoots() {
            for (int i = 0; i < SceneManager.sceneCount; i++) {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) {
                    continue;
                }

                foreach (GameObject root in scene.GetRootGameObjects()) {
                    yield return root;
                }
            }

            foreach (GameObject root in DontDestroyOnLoadRoots()) {
                yield return root;
            }
        }

        private static IEnumerable<GameObject> DontDestroyOnLoadRoots() {
            var probe = new GameObject("[DebugBridge probe]");
            Object.DontDestroyOnLoad(probe);
            GameObject[] roots = probe.scene.GetRootGameObjects();
            Object.DestroyImmediate(probe);
            foreach (GameObject root in roots) {
                if (root != null && (root.hideFlags & HideFlags.HideInHierarchy) == 0) {
                    yield return root;
                }
            }
        }

        /// <summary>Slash separated path from the root. A name shared by siblings gets [n], counting from 0.</summary>
        public static string GetPath(Transform t) {
            var parts = new List<string>();
            while (t != null) {
                parts.Add(Segment(t));
                t = t.parent;
            }

            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string Segment(Transform t) {
            Transform parent = t.parent;
            int index = 0;
            int count = 0;
            if (parent != null) {
                for (int i = 0; i < parent.childCount; i++) {
                    Transform sibling = parent.GetChild(i);
                    if (sibling.name != t.name) {
                        continue;
                    }

                    if (sibling == t) {
                        index = count;
                    }

                    count++;
                }
            } else {
                foreach (GameObject root in t.gameObject.scene.GetRootGameObjects()) {
                    if (root.name != t.name) {
                        continue;
                    }

                    if (root.transform == t) {
                        index = count;
                    }

                    count++;
                }
            }

            return count > 1 ? $"{t.name}[{index}]" : t.name;
        }

        public static GameObject FindByPath(string path) {
            string[] parts = path.Trim('/').Split('/');
            if (parts.Length == 0) {
                return null;
            }

            ParseSegment(parts[0], out string rootName, out int rootIndex);
            int seen = 0;
            foreach (GameObject root in AllRoots()) {
                if (root.name != rootName) {
                    continue;
                }

                if (seen++ != rootIndex) {
                    continue;
                }

                Transform current = root.transform;
                for (int i = 1; i < parts.Length && current != null; i++) {
                    current = FindChild(current, parts[i]);
                }

                if (current != null) {
                    return current.gameObject;
                }
            }

            return null;
        }

        private static Transform FindChild(Transform parent, string segment) {
            ParseSegment(segment, out string name, out int index);
            int seen = 0;
            for (int i = 0; i < parent.childCount; i++) {
                Transform child = parent.GetChild(i);
                if (child.name == name && seen++ == index) {
                    return child;
                }
            }

            return null;
        }

        private static void ParseSegment(string segment, out string name, out int index) {
            index = 0;
            name = segment;
            if (segment.EndsWith("]")) {
                int open = segment.LastIndexOf('[');
                if (open > 0 && int.TryParse(segment.Substring(open + 1, segment.Length - open - 2), out int i)) {
                    name = segment.Substring(0, open);
                    index = i;
                }
            }
        }

        public static IEnumerable<GameObject> FindByName(string name, bool includeInactive) {
            foreach (GameObject root in AllRoots()) {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(includeInactive)) {
                    if (t.name == name) {
                        yield return t.gameObject;
                    }
                }
            }
        }

        // ---------- geometry ----------

        /// <summary>On-screen rectangle (top left origin) of a UI element or a renderer.</summary>
        public static bool TryGetScreenRect(GameObject go, out Rect rect) {
            rect = default;
            var corners = new Vector3[4];
            Camera camera = null;
            bool isUi = false;

            if (go.transform is RectTransform rt) {
                Canvas canvas = go.GetComponentInParent<Canvas>();
                if (canvas != null) {
                    Canvas root = canvas.rootCanvas;
                    camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : (root.worldCamera != null ? root.worldCamera : Camera.main);
                    rt.GetWorldCorners(corners);
                    isUi = true;
                }
            }

            if (!isUi) {
                Renderer renderer = go.GetComponent<Renderer>();
                Collider2D collider2D = go.GetComponent<Collider2D>();
                Bounds bounds;
                if (renderer != null) {
                    bounds = renderer.bounds;
                } else if (collider2D != null) {
                    bounds = collider2D.bounds;
                } else {
                    return false;
                }

                camera = Camera.main;
                if (camera == null) {
                    return false;
                }

                corners[0] = new Vector3(bounds.min.x, bounds.min.y, bounds.center.z);
                corners[1] = new Vector3(bounds.min.x, bounds.max.y, bounds.center.z);
                corners[2] = new Vector3(bounds.max.x, bounds.max.y, bounds.center.z);
                corners[3] = new Vector3(bounds.max.x, bounds.min.y, bounds.center.z);
            }

            Vector2 min = new(float.MaxValue, float.MaxValue);
            Vector2 max = new(float.MinValue, float.MinValue);
            foreach (Vector3 corner in corners) {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(camera, corner);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }

            rect = new Rect(min.x, Screen.height - max.y, max.x - min.x, max.y - min.y);
            return true;
        }

        public static bool IsOnScreen(Rect rect) {
            return rect.width > 0.5f && rect.height > 0.5f &&
                   rect.xMax > 0 && rect.yMax > 0 && rect.xMin < Screen.width && rect.yMin < Screen.height;
        }

        /// <summary>What uGUI (and any physics raycasters) would hit at a point, top first.</summary>
        public static List<RaycastResult> RaycastAt(Vector2 topLeft) {
            var results = new List<RaycastResult>();
            EventSystem es = EventSystem.current;
            if (es == null) {
                return results;
            }

            var data = new PointerEventData(es) { position = TopLeftToUnity(topLeft) };
            es.RaycastAll(data, results);
            return results;
        }

        public static GameObject TopHitAt(Vector2 topLeft) {
            List<RaycastResult> hits = RaycastAt(topLeft);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        /// <summary>True when a click at the element's center would land on it or on one of its children.</summary>
        public static bool IsReachable(GameObject go, Rect rect) {
            GameObject top = TopHitAt(rect.center);
            return top != null && (top == go || top.transform.IsChildOf(go.transform));
        }

        // ---------- text ----------

        /// <summary>Text of a component that has a public string "text" property: Text, TMP_Text, input fields.</summary>
        public static string GetText(Component c) {
            if (c == null) {
                return null;
            }

            Type type = c.GetType();
            if (!TextProperties.TryGetValue(type, out PropertyInfo prop)) {
                prop = type.GetProperty("text", BindingFlags.Instance | BindingFlags.Public);
                if (prop != null && (prop.PropertyType != typeof(string) || !prop.CanRead)) {
                    prop = null;
                }

                TextProperties[type] = prop;
            }

            if (prop == null) {
                return null;
            }

            try {
                return prop.GetValue(c) as string;
            } catch {
                return null;
            }
        }

        public static string CleanText(string s) {
            if (string.IsNullOrEmpty(s)) {
                return s;
            }

            s = RichTextTags.Replace(s, "");
            return Regex.Replace(s, @"\s+", " ").Trim();
        }

        /// <summary>Visible text of an element and its active children, joined with " | ".</summary>
        public static string CollectText(GameObject go, int maxLength = 160) {
            var sb = new StringBuilder();
            foreach (Graphic g in go.GetComponentsInChildren<Graphic>(false)) {
                if (!g.enabled) {
                    continue;
                }

                string text = CleanText(GetText(g));
                if (string.IsNullOrEmpty(text)) {
                    continue;
                }

                if (sb.Length > 0) {
                    sb.Append(" | ");
                }

                sb.Append(text);
                if (sb.Length >= maxLength) {
                    break;
                }
            }

            return sb.Length > maxLength ? sb.ToString(0, maxLength) + "…" : sb.ToString();
        }

        public static bool IsVisibleGraphic(Graphic g) {
            if (!g.enabled || !g.gameObject.activeInHierarchy || g.color.a < 0.02f) {
                return false;
            }

            CanvasRenderer cr = g.canvasRenderer;
            if (cr != null && (cr.cull || cr.GetInheritedAlpha() < 0.02f)) {
                return false;
            }

            return true;
        }

        // ---------- interactive elements ----------

        public static bool IsInteractiveHandler(MonoBehaviour mb) {
            if (mb == null || !mb.isActiveAndEnabled) {
                return false;
            }

            if (mb is EventSystem || mb is BaseInputModule || mb is BaseRaycaster || mb is BaseInput) {
                return false;
            }

            return mb is IPointerClickHandler || mb is IPointerDownHandler || mb is IPointerUpHandler ||
                   mb is IBeginDragHandler || mb is IDragHandler || mb is IDropHandler ||
                   mb is IScrollHandler || mb is ISubmitHandler || mb is EventTrigger;
        }

        /// <summary>Resolves a target from path=, name= or text= arguments.</summary>
        public static GameObject ResolveTarget(BridgeArgs args) {
            if (args.Has("path")) {
                return FindByPath(args.Get("path"));
            }

            if (args.Has("name")) {
                string name = args.Get("name");
                GameObject fallback = null;
                foreach (GameObject go in FindByName(name, false)) {
                    fallback ??= go;
                    if (TryGetScreenRect(go, out Rect r) && IsOnScreen(r) && IsReachable(go, r)) {
                        return go;
                    }
                }

                return fallback;
            }

            if (args.Has("text")) {
                // Best match first: reachable, then the whole text equal to the needle, then the smallest element.
                string needle = args.Get("text").Trim();
                GameObject best = null;
                (int reach, int exact, float area) bestScore = (int.MaxValue, int.MaxValue, float.MaxValue);
                var seen = new HashSet<GameObject>();
                foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                    if (!IsInteractiveHandler(mb) || !seen.Add(mb.gameObject)) {
                        continue;
                    }

                    string text = CollectText(mb.gameObject, 400);
                    if (string.IsNullOrEmpty(text) || text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0) {
                        continue;
                    }

                    bool hasRect = TryGetScreenRect(mb.gameObject, out Rect r) && IsOnScreen(r);
                    var score = (
                        reach: hasRect && IsReachable(mb.gameObject, r) ? 0 : 1,
                        exact: text.Equals(needle, StringComparison.OrdinalIgnoreCase) ? 0 : 1,
                        area: hasRect ? r.width * r.height : float.MaxValue);
                    if (score.CompareTo(bestScore) < 0) {
                        bestScore = score;
                        best = mb.gameObject;
                    }
                }

                return best;
            }

            return null;
        }

        /// <summary>Point to act on: x,y (top left) or the center of a path/name/text target.</summary>
        public static Vector2 ResolvePoint(BridgeArgs args, string xKey = "x", string yKey = "y") {
            if (args.Has(xKey) || args.Has(yKey)) {
                return new Vector2(args.RequireFloat(xKey), args.RequireFloat(yKey));
            }

            GameObject target = ResolveTarget(args);
            if (target == null) {
                throw new BridgeArgException("target not found: give x and y, or path, name or text of an active object");
            }

            if (!TryGetScreenRect(target, out Rect rect) || !IsOnScreen(rect)) {
                throw new BridgeArgException($"target '{GetPath(target.transform)}' is not on screen");
            }

            return rect.center;
        }
    }
}
#endif
