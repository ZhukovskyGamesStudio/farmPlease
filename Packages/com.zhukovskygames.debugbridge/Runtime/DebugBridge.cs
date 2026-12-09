#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
#define DEBUG_BRIDGE_ENABLED
#endif

#if DEBUG_BRIDGE_ENABLED
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#endif

namespace ZhukovskyGames.DebugBridge {
    /// <summary>
    /// Entry point of the bridge. It starts by itself when the game is launched with <c>-debugbridge</c>
    /// in the editor, a development build or a build with the <c>DEBUG_BRIDGE</c> define.
    /// In release builds only <see cref="IsActive"/> remains, always false; everything else is compiled out,
    /// so wrap your own command registration in <c>#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE</c>.
    /// </summary>
    public static class DebugBridge {
#if !DEBUG_BRIDGE_ENABLED
        public static bool IsActive => false;
#else
        public const string Version = "1.0.0";
        public const int DefaultPort = 17777;

        public delegate IEnumerator CommandHandler(BridgeArgs args, BridgeResult result);

        internal sealed class Command {
            public string Name;
            public string Help;
            public CommandHandler Handler;
        }

        internal static readonly Dictionary<string, Command> Commands = new(StringComparer.OrdinalIgnoreCase);

        private static BridgeServer _server;
        private static BridgeRunner _runner;

        /// <summary>True while the bridge listens for commands and drives virtual input.</summary>
        public static bool IsActive { get; private set; }

        public static int Port { get; private set; }

        /// <summary>Folder where screenshots go when no path is given.</summary>
        public static string OutputFolder { get; set; }

        /// <summary>Game sound stays on only with <c>-debugbridge-sound</c>.</summary>
        public static bool MuteAudio { get; set; } = true;

        /// <summary>Frame rate cap while the bridge runs, so a hidden game does not load the machine. 0 keeps the game's own.</summary>
        public static int FrameRateCap { get; set; } = 30;

        /// <summary>
        /// Registers a command that answers in the same frame. Return JSON (starting with { or [) or plain text.
        /// Commands can be registered at any time, before or after the bridge starts.
        /// </summary>
        public static void RegisterCommand(string name, Func<BridgeArgs, string> handler, string help = null) {
            RegisterCommand(name, (args, result) => RunSync(handler, args, result), help);
        }

        /// <summary>Registers a command that may take several frames: yield null, WaitForEndOfFrame, WaitForSecondsRealtime.</summary>
        public static void RegisterCommand(string name, CommandHandler handler, string help = null) {
            Commands[name] = new Command { Name = name, Help = help ?? string.Empty, Handler = handler };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            Stop();
            Commands.Clear();
            VirtualInput.Reset();
            BuiltinCommands.Register();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoStart() {
            if (!CommandLine.Has("-debugbridge")) {
                return;
            }

            MuteAudio = !CommandLine.Has("-debugbridge-sound");
            OutputFolder = CommandLine.Get("-debugbridge-out", null);
            FrameRateCap = CommandLine.GetInt("-debugbridge-fps", FrameRateCap);
            Start(CommandLine.GetInt("-debugbridge-port", DefaultPort));
        }

        /// <summary>Starts the bridge by hand, for example from a test or an editor tool.</summary>
        public static void Start(int port = DefaultPort) {
            if (IsActive) {
                return;
            }

            if (string.IsNullOrEmpty(OutputFolder)) {
                OutputFolder = System.IO.Path.Combine(Application.temporaryCachePath, "DebugBridge");
            }

            var go = new GameObject("[DebugBridge]");
            go.hideFlags = HideFlags.HideInHierarchy;
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<BridgeRunner>();

            _server = new BridgeServer(_runner.Enqueue);
            if (!_server.Start(port, out string error)) {
                Debug.LogError($"[DebugBridge] could not listen on 127.0.0.1:{port}: {error}");
                UnityEngine.Object.Destroy(go);
                _server = null;
                _runner = null;
                return;
            }

            if (FrameRateCap > 0) {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = FrameRateCap;
            }

            Port = port;
            IsActive = true;
            VirtualInput.Active = true;
            VirtualInput.MousePosition = new Vector2(-1000f, -1000f);
            Debug.Log($"[DebugBridge] {Version} listening on http://127.0.0.1:{port}/ (screenshots: {OutputFolder})");
        }

        public static void Stop() {
            _server?.Stop();
            _server = null;
            if (_runner != null) {
                UnityEngine.Object.Destroy(_runner.gameObject);
            }

            _runner = null;
            IsActive = false;
            VirtualInput.Active = false;
        }

        private static IEnumerator RunSync(Func<BridgeArgs, string> handler, BridgeArgs args, BridgeResult result) {
            string answer = handler(args);
            if (answer != null) {
                string trimmed = answer.TrimStart();
                if (trimmed.StartsWith("{") || trimmed.StartsWith("[")) {
                    result.Json(answer);
                } else {
                    result.Text(answer);
                }
            }

            yield break;
        }
#endif
    }
}
