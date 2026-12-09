#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
using System.Collections.Generic;
using UnityEngine;

namespace ZhukovskyGames.DebugBridge {
    /// <summary>Keeps the last log messages so /log can return what happened after a command.</summary>
    internal static class BridgeLog {
        public struct Entry {
            public long Id;
            public float Time;
            public LogType Type;
            public string Message;
            public string Stack;
        }

        private const int Capacity = 1000;
        private static readonly object Lock = new();
        private static readonly Queue<Entry> Entries = new();
        private static long _nextId = 1;
        private static bool _attached;
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

        public static long LastId {
            get {
                lock (Lock) {
                    return _nextId - 1;
                }
            }
        }

        public static void Attach() {
            if (_attached) {
                return;
            }

            _attached = true;
            Application.logMessageReceivedThreaded += OnLog;
        }

        public static void Detach() {
            if (!_attached) {
                return;
            }

            _attached = false;
            Application.logMessageReceivedThreaded -= OnLog;
        }

        public static List<Entry> Since(long afterId, int max, bool errorsOnly) {
            var result = new List<Entry>();
            lock (Lock) {
                foreach (Entry e in Entries) {
                    if (e.Id <= afterId) {
                        continue;
                    }

                    if (errorsOnly && e.Type == LogType.Log) {
                        continue;
                    }

                    result.Add(e);
                }
            }

            if (result.Count > max) {
                result.RemoveRange(0, result.Count - max);
            }

            return result;
        }

        private static void OnLog(string message, string stackTrace, LogType type) {
            lock (Lock) {
                Entries.Enqueue(new Entry {
                    Id = _nextId++,
                    Time = (float)Clock.Elapsed.TotalSeconds, // log callbacks can come from any thread
                    Type = type,
                    Message = message,
                    Stack = type == LogType.Log ? null : stackTrace
                });

                while (Entries.Count > Capacity) {
                    Entries.Dequeue();
                }
            }
        }
    }
}
#endif
