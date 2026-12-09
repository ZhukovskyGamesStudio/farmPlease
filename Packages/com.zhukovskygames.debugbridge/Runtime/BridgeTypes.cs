#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ZhukovskyGames.DebugBridge {
    /// <summary>Query string and form arguments of a request.</summary>
    public sealed class BridgeArgs {
        private readonly Dictionary<string, string> _values;

        public BridgeArgs(Dictionary<string, string> values) {
            _values = values ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public IReadOnlyDictionary<string, string> All => _values;

        public bool Has(string name) => _values.ContainsKey(name);

        public string Get(string name, string fallback = null) => _values.TryGetValue(name, out string v) ? v : fallback;

        public string Require(string name) {
            if (!_values.TryGetValue(name, out string v) || string.IsNullOrEmpty(v)) {
                throw new BridgeArgException($"missing argument '{name}'");
            }

            return v;
        }

        public int GetInt(string name, int fallback) {
            string v = Get(name);
            if (v == null) {
                return fallback;
            }

            if (!int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)) {
                throw new BridgeArgException($"argument '{name}' must be an integer");
            }

            return result;
        }

        public float GetFloat(string name, float fallback) {
            string v = Get(name);
            if (v == null) {
                return fallback;
            }

            if (!float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float result)) {
                throw new BridgeArgException($"argument '{name}' must be a number");
            }

            return result;
        }

        public float RequireFloat(string name) {
            Require(name);
            return GetFloat(name, 0f);
        }

        public bool GetBool(string name, bool fallback = false) {
            string v = Get(name);
            if (v == null) {
                return fallback;
            }

            return v == "" || v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Thrown for a bad request: answered with status 400 and the message.</summary>
    public sealed class BridgeArgException : Exception {
        public BridgeArgException(string message) : base(message) { }
    }

    /// <summary>What a command answers. JSON by default; a command that sets nothing answers {"ok":true}.</summary>
    public sealed class BridgeResult {
        public int Status { get; private set; } = 200;
        public string Body { get; private set; }
        public string ContentType { get; private set; } = "application/json; charset=utf-8";

        public void Json(string json) {
            Body = json;
            ContentType = "application/json; charset=utf-8";
        }

        public void Json(JsonWriter writer) => Json(writer.ToString());

        public void Text(string text) {
            Body = text;
            ContentType = "text/plain; charset=utf-8";
        }

        public void Fail(string message, int status = 400) {
            Status = status;
            Json(new JsonWriter().BeginObject().Prop("error", message).EndObject().ToString());
        }

        internal void EnsureBody() {
            if (Body == null) {
                Json("{\"ok\":true}");
            }
        }
    }

    /// <summary>Small JSON writer, enough for command answers.</summary>
    public sealed class JsonWriter {
        private readonly StringBuilder _sb = new();
        private readonly Stack<bool> _isFirst = new();
        private bool _afterKey;

        public JsonWriter BeginObject() {
            Separator();
            _sb.Append('{');
            _isFirst.Push(true);
            return this;
        }

        public JsonWriter EndObject() {
            _isFirst.Pop();
            _sb.Append('}');
            return this;
        }

        public JsonWriter BeginArray() {
            Separator();
            _sb.Append('[');
            _isFirst.Push(true);
            return this;
        }

        public JsonWriter EndArray() {
            _isFirst.Pop();
            _sb.Append(']');
            return this;
        }

        public JsonWriter Key(string key) {
            Separator();
            AppendString(key);
            _sb.Append(':');
            _afterKey = true;
            return this;
        }

        public JsonWriter Value(string value) {
            Separator();
            if (value == null) {
                _sb.Append("null");
            } else {
                AppendString(value);
            }

            return this;
        }

        public JsonWriter Value(long value) {
            Separator();
            _sb.Append(value.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public JsonWriter Value(double value) {
            Separator();
            if (double.IsNaN(value) || double.IsInfinity(value)) {
                _sb.Append("null");
            } else {
                _sb.Append(Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture));
            }

            return this;
        }

        public JsonWriter Value(bool value) {
            Separator();
            _sb.Append(value ? "true" : "false");
            return this;
        }

        /// <summary>Writes already serialized JSON as a value.</summary>
        public JsonWriter Raw(string json) {
            Separator();
            _sb.Append(string.IsNullOrEmpty(json) ? "null" : json);
            return this;
        }

        public JsonWriter Prop(string key, string value) => Key(key).Value(value);
        public JsonWriter Prop(string key, long value) => Key(key).Value(value);
        public JsonWriter Prop(string key, double value) => Key(key).Value(value);
        public JsonWriter Prop(string key, bool value) => Key(key).Value(value);

        public override string ToString() => _sb.ToString();

        private void Separator() {
            if (_afterKey) {
                _afterKey = false;
                return;
            }

            if (_isFirst.Count == 0) {
                return;
            }

            if (_isFirst.Peek()) {
                _isFirst.Pop();
                _isFirst.Push(false);
            } else {
                _sb.Append(',');
            }
        }

        private void AppendString(string s) {
            _sb.Append('"');
            foreach (char c in s) {
                switch (c) {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) {
                            _sb.Append("\\u").Append(((int)c).ToString("x4"));
                        } else {
                            _sb.Append(c);
                        }

                        break;
                }
            }

            _sb.Append('"');
        }
    }

    internal static class CommandLine {
        private static string[] Args => Environment.GetCommandLineArgs();

        public static bool Has(string name) => Array.FindIndex(Args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase)) >= 0;

        public static string Get(string name, string fallback) {
            string[] args = Args;
            int i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        public static int GetInt(string name, int fallback) {
            return int.TryParse(Get(name, null), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
        }
    }
}
#endif
