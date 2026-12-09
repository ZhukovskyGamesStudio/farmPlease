#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ZhukovskyGames.DebugBridge {
    /// <summary>Commands every game gets. Coordinates are window pixels, origin at the top left.</summary>
    internal static class BuiltinCommands {
        private const string PointHelp = "x=&y= (top left origin) or path=, name=, text= of an element";

        public static void Register() {
            DebugBridge.RegisterCommand("help", Help, "list commands");
            DebugBridge.RegisterCommand("ping", Ping, "version, scene, screen size, frame, fps");
            DebugBridge.RegisterCommand("screenshot", Screenshot, "save a PNG and return its path. scale=0.5, region=x,y,w,h, path=");
            DebugBridge.RegisterCommand("click", Click, $"left click. {PointHelp}. button=left|right|middle, hold=seconds, wait=seconds after");
            DebugBridge.RegisterCommand("move", Move, $"move the virtual mouse (hover). {PointHelp}");
            DebugBridge.RegisterCommand("drag", Drag, "press at x1,y1, move to x2,y2, release. duration=seconds, button=");
            DebugBridge.RegisterCommand("scroll", Scroll, $"mouse wheel. dy=1 (up) or -1, dx=. {PointHelp}");
            DebugBridge.RegisterCommand("key", Key, "press a key: code=Space|Escape|Alpha1|... (UnityEngine.KeyCode), hold=seconds");
            DebugBridge.RegisterCommand("type", TypeText, "set text of an input field: text=, path= or the selected field, submit=1");
            DebugBridge.RegisterCommand("ui", Ui, "interactive elements with text, rect and whether a click reaches them. all=1 adds hidden ones");
            DebugBridge.RegisterCommand("texts", Texts, "visible texts on screen, top to bottom");
            DebugBridge.RegisterCommand("hit", Hit, "what a click at x,y would hit, top first");
            DebugBridge.RegisterCommand("hierarchy", Hierarchy, "scene tree as text. path= to start from, depth=3, inactive=1, components=1");
            DebugBridge.RegisterCommand("find", Find, "paths of objects by name=, inactive=1");
            DebugBridge.RegisterCommand("log", Log, "recent log. since=id, n=50, errors=1");
            DebugBridge.RegisterCommand("wait", Wait, "wait seconds= (real time) or frames=");
            DebugBridge.RegisterCommand("timescale", TimeScale, "get or set Time.timeScale: value=");
            DebugBridge.RegisterCommand("quit", Quit, "quit the game");
        }

        // ---------- info ----------

        private static IEnumerator Help(BridgeArgs args, BridgeResult result) {
            var sb = new StringBuilder();
            sb.AppendLine($"DebugBridge {DebugBridge.Version} on http://127.0.0.1:{DebugBridge.Port}/  (GET /command?arg=value)");
            sb.AppendLine("Screen coordinates are window pixels with the origin at the TOP LEFT, as in screenshots.");
            sb.AppendLine();
            foreach (DebugBridge.Command c in DebugBridge.Commands.Values.OrderBy(c => c.Name)) {
                sb.Append(c.Name.PadRight(12)).AppendLine(c.Help);
            }

            result.Text(sb.ToString());
            yield break;
        }

        private static IEnumerator Ping(BridgeArgs args, BridgeResult result) {
            var w = new JsonWriter().BeginObject()
                .Prop("version", DebugBridge.Version)
                .Prop("product", Application.productName)
                .Prop("unity", Application.unityVersion)
                .Key("scenes").BeginArray();
            for (int i = 0; i < SceneManager.sceneCount; i++) {
                w.Value(SceneManager.GetSceneAt(i).name);
            }

            w.EndArray()
                .Prop("width", Screen.width)
                .Prop("height", Screen.height)
                .Prop("frame", Time.frameCount)
                .Prop("time", Time.realtimeSinceStartup)
                .Prop("fps", Time.smoothDeltaTime > 0 ? 1f / Time.smoothDeltaTime : 0f)
                .Prop("timeScale", Time.timeScale)
                .Prop("lastLogId", BridgeLog.LastId)
                .EndObject();
            result.Json(w);
            yield break;
        }

        // ---------- screenshot ----------

        private static IEnumerator Screenshot(BridgeArgs args, BridgeResult result) {
            float scale = Mathf.Clamp(args.GetFloat("scale", 1f), 0.05f, 1f);
            string region = args.Get("region");
            string path = args.Get("path");

            yield return new WaitForEndOfFrame();

            // Read the back buffer directly: no dependency on the ScreenCapture module.
            var full = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            full.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
            full.Apply(false);
            Texture2D shot = full;
            try {
                if (!string.IsNullOrEmpty(region)) {
                    shot = Crop(full, region);
                }

                if (scale < 0.999f) {
                    Texture2D scaled = Scale(shot, scale);
                    if (shot != full) {
                        Object.Destroy(shot);
                    }

                    shot = scaled;
                }

                if (string.IsNullOrEmpty(path)) {
                    Directory.CreateDirectory(DebugBridge.OutputFolder);
                    path = Path.Combine(DebugBridge.OutputFolder, $"shot_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
                } else {
                    string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                    if (!string.IsNullOrEmpty(dir)) {
                        Directory.CreateDirectory(dir);
                    }
                }

                File.WriteAllBytes(path, shot.EncodeToPNG());
                result.Json(new JsonWriter().BeginObject()
                    .Prop("path", Path.GetFullPath(path))
                    .Prop("width", shot.width)
                    .Prop("height", shot.height)
                    .Prop("screenWidth", Screen.width)
                    .Prop("screenHeight", Screen.height)
                    .Prop("scale", scale)
                    .EndObject());
            } finally {
                if (shot != full) {
                    Object.Destroy(shot);
                }

                Object.Destroy(full);
            }
        }

        private static Texture2D Crop(Texture2D source, string region) {
            string[] parts = region.Split(',');
            if (parts.Length != 4) {
                throw new BridgeArgException("region must be x,y,w,h");
            }

            int[] v = parts.Select(p => (int)float.Parse(p, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            int x = Mathf.Clamp(v[0], 0, source.width - 1);
            int yTop = Mathf.Clamp(v[1], 0, source.height - 1);
            int w = Mathf.Clamp(v[2], 1, source.width - x);
            int h = Mathf.Clamp(v[3], 1, source.height - yTop);
            int y = source.height - yTop - h;

            var cropped = new Texture2D(w, h, TextureFormat.RGB24, false);
            cropped.SetPixels(source.GetPixels(x, y, w, h));
            cropped.Apply();
            return cropped;
        }

        private static Texture2D Scale(Texture2D source, float scale) {
            int w = Mathf.Max(1, Mathf.RoundToInt(source.width * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            try {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                var scaled = new Texture2D(w, h, TextureFormat.RGB24, false);
                scaled.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                scaled.Apply();
                return scaled;
            } finally {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        // ---------- pointer ----------

        private static int Button(BridgeArgs args) {
            string b = args.Get("button", "left").ToLowerInvariant();
            return b switch {
                "left" or "0" => 0,
                "right" or "1" => 1,
                "middle" or "2" => 2,
                _ => throw new BridgeArgException("button must be left, right or middle")
            };
        }

        private static int NextFrame => Time.frameCount + 1;

        private static IEnumerator Click(BridgeArgs args, BridgeResult result) {
            Vector2 point = BridgeUi.ResolvePoint(args);
            int button = Button(args);
            float hold = args.GetFloat("hold", 0f);
            float waitAfter = args.GetFloat("wait", 0.1f);

            GameObject hit = BridgeUi.TopHitAt(point);
            VirtualInput.MousePosition = BridgeUi.TopLeftToUnity(point);
            yield return null; // hover first, like a real cursor arriving

            VirtualInput.PressMouse(button, NextFrame);
            yield return null;
            if (hold > 0f) {
                yield return new WaitForSecondsRealtime(hold);
            }

            VirtualInput.ReleaseMouse(button, NextFrame);
            yield return null;
            yield return null;
            if (waitAfter > 0f) {
                yield return new WaitForSecondsRealtime(waitAfter);
            }

            result.Json(new JsonWriter().BeginObject()
                .Key("point").BeginArray().Value(point.x).Value(point.y).EndArray()
                .Prop("hit", hit != null ? BridgeUi.GetPath(hit.transform) : null)
                .EndObject());
        }

        private static IEnumerator Move(BridgeArgs args, BridgeResult result) {
            Vector2 point = BridgeUi.ResolvePoint(args);
            VirtualInput.MousePosition = BridgeUi.TopLeftToUnity(point);
            yield return null;
            yield return null;
            GameObject hit = BridgeUi.TopHitAt(point);
            result.Json(new JsonWriter().BeginObject()
                .Key("point").BeginArray().Value(point.x).Value(point.y).EndArray()
                .Prop("hit", hit != null ? BridgeUi.GetPath(hit.transform) : null)
                .EndObject());
        }

        private static IEnumerator Drag(BridgeArgs args, BridgeResult result) {
            Vector2 from = new(args.RequireFloat("x1"), args.RequireFloat("y1"));
            Vector2 to = new(args.RequireFloat("x2"), args.RequireFloat("y2"));
            float duration = Mathf.Max(0.05f, args.GetFloat("duration", 0.4f));
            int button = Button(args);
            float waitAfter = args.GetFloat("wait", 0.1f);

            GameObject hit = BridgeUi.TopHitAt(from);
            VirtualInput.MousePosition = BridgeUi.TopLeftToUnity(from);
            yield return null;
            VirtualInput.PressMouse(button, NextFrame);
            yield return null;
            yield return null;

            float start = Time.realtimeSinceStartup;
            int steps = 0;
            while (true) {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / duration);
                VirtualInput.MousePosition = BridgeUi.TopLeftToUnity(Vector2.Lerp(from, to, t));
                steps++;
                if (t >= 1f && steps >= 6) {
                    break;
                }

                yield return null;
            }

            yield return null;
            VirtualInput.ReleaseMouse(button, NextFrame);
            yield return null;
            yield return null;
            if (waitAfter > 0f) {
                yield return new WaitForSecondsRealtime(waitAfter);
            }

            GameObject drop = BridgeUi.TopHitAt(to);
            result.Json(new JsonWriter().BeginObject()
                .Prop("from", hit != null ? BridgeUi.GetPath(hit.transform) : null)
                .Prop("to", drop != null ? BridgeUi.GetPath(drop.transform) : null)
                .Prop("frames", steps)
                .EndObject());
        }

        private static IEnumerator Scroll(BridgeArgs args, BridgeResult result) {
            if (args.Has("x") || args.Has("y") || args.Has("path") || args.Has("name") || args.Has("text")) {
                VirtualInput.MousePosition = BridgeUi.TopLeftToUnity(BridgeUi.ResolvePoint(args));
                yield return null;
            }

            VirtualInput.Scroll(new Vector2(args.GetFloat("dx", 0f), args.GetFloat("dy", 1f)), NextFrame);
            yield return null;
            yield return null;
        }

        // ---------- keyboard ----------

        private static IEnumerator Key(BridgeArgs args, BridgeResult result) {
            string code = args.Require("code");
            if (!Enum.TryParse(code, true, out KeyCode key)) {
                throw new BridgeArgException($"unknown key code '{code}', use UnityEngine.KeyCode names");
            }

            float hold = args.GetFloat("hold", 0f);
            VirtualInput.PressKey(key, NextFrame);
            yield return null;
            if (hold > 0f) {
                yield return new WaitForSecondsRealtime(hold);
            }

            VirtualInput.ReleaseKey(key, NextFrame);
            yield return null;
            yield return null;
            float waitAfter = args.GetFloat("wait", 0.1f);
            if (waitAfter > 0f) {
                yield return new WaitForSecondsRealtime(waitAfter);
            }
        }

        private static IEnumerator TypeText(BridgeArgs args, BridgeResult result) {
            string text = args.Get("text") ?? args.Get("body") ?? throw new BridgeArgException("missing argument 'text'");
            GameObject target = args.Has("path") || args.Has("name") ? BridgeUi.ResolveTarget(args) : EventSystem.current?.currentSelectedGameObject;
            if (target == null) {
                throw new BridgeArgException("no input field: give path= or name=, or click the field first");
            }

            Component field = target.GetComponents<Component>()
                .FirstOrDefault(c => c != null && c.GetType().Name.EndsWith("InputField") && BridgeUi.GetText(c) != null);
            if (field == null) {
                throw new BridgeArgException($"'{BridgeUi.GetPath(target.transform)}' has no input field");
            }

            field.GetType().GetProperty("text")!.SetValue(field, text);
            if (args.GetBool("submit")) {
                InvokeEvent(field, "onEndEdit", text);
                InvokeEvent(field, "onSubmit", text);
            }

            yield return null;
            result.Json(new JsonWriter().BeginObject()
                .Prop("path", BridgeUi.GetPath(target.transform))
                .Prop("text", BridgeUi.GetText(field))
                .EndObject());
        }

        private static void InvokeEvent(Component field, string member, string text) {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type type = field.GetType();
            object evt = type.GetProperty(member, flags)?.GetValue(field) ?? type.GetField(member, flags)?.GetValue(field) ??
                type.GetField("m_" + char.ToUpperInvariant(member[0]) + member.Substring(1), flags)?.GetValue(field);
            evt?.GetType().GetMethod("Invoke", new[] { typeof(string) })?.Invoke(evt, new object[] { text });
        }

        // ---------- inspection ----------

        private static IEnumerator Ui(BridgeArgs args, BridgeResult result) {
            bool all = args.GetBool("all");
            var seen = new HashSet<GameObject>();
            var items = new List<(GameObject go, Rect rect, bool reachable, string kinds, bool interactable)>();

            foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (!BridgeUi.IsInteractiveHandler(mb) || !seen.Add(mb.gameObject)) {
                    continue;
                }

                GameObject go = mb.gameObject;
                bool hasRect = BridgeUi.TryGetScreenRect(go, out Rect rect);
                bool onScreen = hasRect && BridgeUi.IsOnScreen(rect);
                bool reachable = onScreen && BridgeUi.IsReachable(go, rect);
                if (!all && !reachable) {
                    continue;
                }

                string kinds = string.Join(",", go.GetComponents<MonoBehaviour>().Where(BridgeUi.IsInteractiveHandler).Select(m => m.GetType().Name).Distinct());
                Selectable selectable = go.GetComponent<Selectable>();
                items.Add((go, rect, reachable, kinds, selectable == null || selectable.IsInteractable()));
            }

            var w = new JsonWriter().BeginObject()
                .Prop("width", Screen.width)
                .Prop("height", Screen.height)
                .Key("elements").BeginArray();
            foreach (var item in items.OrderByDescending(i => i.reachable).ThenBy(i => Mathf.Round(i.rect.y / 10f)).ThenBy(i => i.rect.x)) {
                w.BeginObject()
                    .Prop("path", BridgeUi.GetPath(item.go.transform))
                    .Prop("text", BridgeUi.CollectText(item.go))
                    .Prop("kind", item.kinds)
                    .Key("center").BeginArray().Value(Mathf.Round(item.rect.center.x)).Value(Mathf.Round(item.rect.center.y)).EndArray()
                    .Key("rect").BeginArray().Value(Mathf.Round(item.rect.x)).Value(Mathf.Round(item.rect.y))
                    .Value(Mathf.Round(item.rect.width)).Value(Mathf.Round(item.rect.height)).EndArray()
                    .Prop("reachable", item.reachable)
                    .Prop("interactable", item.interactable)
                    .EndObject();
            }

            w.EndArray().EndObject();
            result.Json(w);
            yield break;
        }

        private static IEnumerator Texts(BridgeArgs args, BridgeResult result) {
            var items = new List<(string text, Rect rect, string path)>();
            foreach (Graphic g in Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                string text = BridgeUi.CleanText(BridgeUi.GetText(g));
                if (string.IsNullOrEmpty(text) || !BridgeUi.IsVisibleGraphic(g)) {
                    continue;
                }

                if (!BridgeUi.TryGetScreenRect(g.gameObject, out Rect rect) || !BridgeUi.IsOnScreen(rect)) {
                    continue;
                }

                items.Add((text, rect, BridgeUi.GetPath(g.transform)));
            }

            var w = new JsonWriter().BeginArray();
            foreach (var item in items.OrderBy(i => Mathf.Round(i.rect.y / 10f)).ThenBy(i => i.rect.x)) {
                w.BeginObject()
                    .Prop("text", item.text)
                    .Key("rect").BeginArray().Value(Mathf.Round(item.rect.x)).Value(Mathf.Round(item.rect.y))
                    .Value(Mathf.Round(item.rect.width)).Value(Mathf.Round(item.rect.height)).EndArray()
                    .Prop("path", item.path)
                    .EndObject();
            }

            w.EndArray();
            result.Json(w);
            yield break;
        }

        private static IEnumerator Hit(BridgeArgs args, BridgeResult result) {
            Vector2 point = new(args.RequireFloat("x"), args.RequireFloat("y"));
            var w = new JsonWriter().BeginArray();
            foreach (RaycastResult r in BridgeUi.RaycastAt(point)) {
                w.BeginObject()
                    .Prop("path", BridgeUi.GetPath(r.gameObject.transform))
                    .Prop("raycaster", r.module != null ? r.module.GetType().Name : null)
                    .EndObject();
            }

            w.EndArray();
            result.Json(w);
            yield break;
        }

        private static IEnumerator Hierarchy(BridgeArgs args, BridgeResult result) {
            int depth = args.GetInt("depth", 3);
            bool inactive = args.GetBool("inactive");
            bool components = args.GetBool("components");
            var sb = new StringBuilder();

            if (args.Has("path")) {
                GameObject start = BridgeUi.FindByPath(args.Get("path"));
                if (start == null) {
                    throw new BridgeArgException("path not found");
                }

                Dump(start.transform, 0, depth, inactive, components, sb);
            } else {
                foreach (GameObject root in BridgeUi.AllRoots()) {
                    Dump(root.transform, 0, depth, inactive, components, sb);
                }
            }

            result.Text(sb.ToString());
            yield break;
        }

        private static void Dump(Transform t, int level, int maxDepth, bool inactive, bool components, StringBuilder sb) {
            if (!inactive && !t.gameObject.activeInHierarchy) {
                return;
            }

            sb.Append(' ', level * 2).Append(t.name);
            if (!t.gameObject.activeSelf) {
                sb.Append(" (inactive)");
            }

            if (components) {
                sb.Append("  [")
                    .Append(string.Join(", ", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name)))
                    .Append(']');
            }

            if (level >= maxDepth && t.childCount > 0) {
                sb.Append($"  (+{t.childCount} children)");
            }

            sb.AppendLine();
            if (level >= maxDepth) {
                return;
            }

            for (int i = 0; i < t.childCount; i++) {
                Dump(t.GetChild(i), level + 1, maxDepth, inactive, components, sb);
            }
        }

        private static IEnumerator Find(BridgeArgs args, BridgeResult result) {
            string name = args.Require("name");
            var w = new JsonWriter().BeginArray();
            foreach (GameObject go in BridgeUi.FindByName(name, args.GetBool("inactive"))) {
                w.Value(BridgeUi.GetPath(go.transform));
            }

            w.EndArray();
            result.Json(w);
            yield break;
        }

        private static IEnumerator Log(BridgeArgs args, BridgeResult result) {
            long since = args.GetInt("since", 0);
            int n = args.GetInt("n", 50);
            var w = new JsonWriter().BeginArray();
            foreach (BridgeLog.Entry e in BridgeLog.Since(since, n, args.GetBool("errors"))) {
                w.BeginObject()
                    .Prop("id", e.Id)
                    .Prop("t", e.Time)
                    .Prop("type", e.Type.ToString())
                    .Prop("message", e.Message);
                if (!string.IsNullOrEmpty(e.Stack)) {
                    w.Prop("stack", string.Join("\n", e.Stack.Split('\n').Take(6)));
                }

                w.EndObject();
            }

            w.EndArray();
            result.Json(w);
            yield break;
        }

        // ---------- control ----------

        private static IEnumerator Wait(BridgeArgs args, BridgeResult result) {
            if (args.Has("frames")) {
                int frames = Mathf.Clamp(args.GetInt("frames", 1), 1, 100000);
                for (int i = 0; i < frames; i++) {
                    yield return null;
                }
            } else {
                yield return new WaitForSecondsRealtime(Mathf.Max(0f, args.GetFloat("seconds", 1f)));
            }
        }

        private static IEnumerator TimeScale(BridgeArgs args, BridgeResult result) {
            if (args.Has("value")) {
                Time.timeScale = Mathf.Max(0f, args.GetFloat("value", 1f));
            }

            result.Json(new JsonWriter().BeginObject().Prop("timeScale", Time.timeScale).EndObject());
            yield break;
        }

        private static IEnumerator Quit(BridgeArgs args, BridgeResult result) {
            result.Json("{\"ok\":true,\"quitting\":true}");
            yield return null;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
#endif
