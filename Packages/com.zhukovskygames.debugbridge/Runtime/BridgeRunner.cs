#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ZhukovskyGames.DebugBridge {
    /// <summary>
    /// Lives on the main thread. Runs queued commands one at a time as coroutines and, every frame,
    /// keeps uGUI fed by the virtual mouse even though the game window never has OS focus.
    /// Runs before other scripts so that input scheduled for a frame is in place when the game reads it.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    [AddComponentMenu("")]
    internal sealed class BridgeRunner : MonoBehaviour {
        private static readonly MethodInfo EventSystemFocus =
            typeof(EventSystem).GetMethod("OnApplicationFocus", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private readonly ConcurrentQueue<BridgeServer.Job> _queue = new();
        private bool _busy;

        public void Enqueue(BridgeServer.Job job) => _queue.Enqueue(job);

        private void Awake() {
            BridgeLog.Attach();
        }

        private void OnDestroy() {
            BridgeLog.Detach();
            while (_queue.TryDequeue(out BridgeServer.Job job)) {
                job.Result.Fail("bridge stopped", 503);
                job.Done.Set();
            }
        }

        private void Update() {
            if (DebugBridge.MuteAudio) {
                AudioListener.volume = 0f;
            }

            FeedEventSystem();

            if (!_busy && _queue.TryDequeue(out BridgeServer.Job next)) {
                StartCoroutine(Execute(next));
            }
        }

        private static void FeedEventSystem() {
            EventSystem es = EventSystem.current;
            if (es == null) {
                return;
            }

            // Standalone input modules ignore all events while the window is unfocused.
            // The bridge window is never focused, so tell the EventSystem it is.
            if (!es.isFocused && EventSystemFocus != null) {
                EventSystemFocus.Invoke(es, new object[] { true });
            }

            BaseInputModule module = es.currentInputModule != null ? es.currentInputModule : es.GetComponent<BaseInputModule>();
            if (module != null && !(module.inputOverride is BridgeBaseInput)) {
                BridgeBaseInput input = es.GetComponent<BridgeBaseInput>();
                if (input == null) {
                    input = es.gameObject.AddComponent<BridgeBaseInput>();
                }

                module.inputOverride = input;
            }
        }

        private IEnumerator Execute(BridgeServer.Job job) {
            _busy = true;
            try {
                if (!DebugBridge.Commands.TryGetValue(job.Command, out DebugBridge.Command command)) {
                    job.Result.Fail($"unknown command '{job.Command}', see /help", 404);
                } else {
                    IEnumerator routine = null;
                    try {
                        routine = command.Handler(job.Args, job.Result);
                    } catch (Exception e) {
                        Report(job.Result, e);
                    }

                    if (routine != null) {
                        yield return Drive(routine, job.Result);
                    }
                }
            } finally {
                _busy = false;
                job.Done.Set();
            }
        }

        /// <summary>Steps a command, catching its exceptions; nested IEnumerators are driven the same way.</summary>
        private static IEnumerator Drive(IEnumerator routine, BridgeResult result) {
            while (true) {
                object current;
                try {
                    if (!routine.MoveNext()) {
                        yield break;
                    }

                    current = routine.Current;
                } catch (Exception e) {
                    Report(result, e);
                    yield break;
                }

                if (current is IEnumerator nested) {
                    yield return Drive(nested, result);
                } else {
                    yield return current;
                }
            }
        }

        private static void Report(BridgeResult result, Exception e) {
            if (e is BridgeArgException) {
                result.Fail(e.Message);
            } else {
                Debug.LogException(e);
                result.Fail(e.GetType().Name + ": " + e.Message, 500);
            }
        }
    }
}
#endif
