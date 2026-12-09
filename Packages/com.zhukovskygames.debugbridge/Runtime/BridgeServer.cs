#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace ZhukovskyGames.DebugBridge {
    /// <summary>
    /// Minimal HTTP/1.1 server on 127.0.0.1 only. Each request becomes a job for the main thread;
    /// the connection waits for its answer. GET and POST (form or raw body) are both accepted.
    /// </summary>
    internal sealed class BridgeServer {
        internal sealed class Job {
            public string Command;
            public BridgeArgs Args;
            public readonly BridgeResult Result = new();
            public readonly ManualResetEventSlim Done = new(false);
        }

        private const int MaxBodyBytes = 1 << 20;

        private readonly Action<Job> _enqueue;
        private TcpListener _listener;
        private Thread _thread;
        private volatile bool _running;

        public BridgeServer(Action<Job> enqueue) {
            _enqueue = enqueue;
        }

        public bool Start(int port, out string error) {
            try {
                _listener = new TcpListener(IPAddress.Loopback, port);
                _listener.Start();
            } catch (Exception e) {
                error = e.Message;
                return false;
            }

            _running = true;
            _thread = new Thread(AcceptLoop) { IsBackground = true, Name = "DebugBridge" };
            _thread.Start();
            error = null;
            return true;
        }

        public void Stop() {
            _running = false;
            try {
                _listener?.Stop();
            } catch {
                // already stopped
            }
        }

        private void AcceptLoop() {
            while (_running) {
                TcpClient client;
                try {
                    client = _listener.AcceptTcpClient();
                } catch {
                    if (!_running) {
                        return;
                    }

                    continue;
                }

                ThreadPool.QueueUserWorkItem(_ => Handle(client));
            }
        }

        private void Handle(TcpClient client) {
            using (client) {
                try {
                    client.NoDelay = true;
                    NetworkStream stream = client.GetStream();
                    if (!TryReadRequest(stream, out string target, out string body)) {
                        Write(stream, 400, "application/json; charset=utf-8", "{\"error\":\"bad request\"}");
                        return;
                    }

                    SplitTarget(target, out string command, out Dictionary<string, string> args);
                    if (!string.IsNullOrEmpty(body)) {
                        if (body.Contains("=") && !body.TrimStart().StartsWith("{")) {
                            ParseQuery(body, args);
                        } else {
                            args["body"] = body;
                        }
                    }

                    var job = new Job { Command = command, Args = new BridgeArgs(args) };
                    int timeout = job.Args.GetInt("timeout", 60) * 1000;
                    _enqueue(job);

                    if (!job.Done.Wait(timeout)) {
                        Write(stream, 504, "application/json; charset=utf-8", "{\"error\":\"timed out waiting for the main thread\"}");
                        return;
                    }

                    job.Result.EnsureBody();
                    Write(stream, job.Result.Status, job.Result.ContentType, job.Result.Body);
                } catch (BridgeArgException e) {
                    TryWriteError(client, 400, e.Message);
                } catch (Exception e) {
                    TryWriteError(client, 500, e.Message);
                }
            }
        }

        private static void TryWriteError(TcpClient client, int status, string message) {
            try {
                string body = new JsonWriter().BeginObject().Prop("error", message).EndObject().ToString();
                Write(client.GetStream(), status, "application/json; charset=utf-8", body);
            } catch {
                // the client is gone
            }
        }

        private static bool TryReadRequest(Stream stream, out string target, out string body) {
            target = null;
            body = null;

            string requestLine = ReadLine(stream);
            if (string.IsNullOrEmpty(requestLine)) {
                return false;
            }

            string[] parts = requestLine.Split(' ');
            if (parts.Length < 2) {
                return false;
            }

            target = parts[1];
            int contentLength = 0;
            string line;
            while (!string.IsNullOrEmpty(line = ReadLine(stream))) {
                int colon = line.IndexOf(':');
                if (colon > 0 && line.Substring(0, colon).Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) {
                    int.TryParse(line.Substring(colon + 1).Trim(), out contentLength);
                }
            }

            if (contentLength > 0) {
                if (contentLength > MaxBodyBytes) {
                    return false;
                }

                byte[] buffer = new byte[contentLength];
                int read = 0;
                while (read < contentLength) {
                    int n = stream.Read(buffer, read, contentLength - read);
                    if (n <= 0) {
                        break;
                    }

                    read += n;
                }

                body = Encoding.UTF8.GetString(buffer, 0, read);
            }

            return true;
        }

        private static string ReadLine(Stream stream) {
            var bytes = new List<byte>(128);
            while (true) {
                int b = stream.ReadByte();
                if (b < 0) {
                    break;
                }

                if (b == '\n') {
                    break;
                }

                if (b != '\r') {
                    bytes.Add((byte)b);
                }

                if (bytes.Count > 16384) {
                    break;
                }
            }

            return Encoding.UTF8.GetString(bytes.ToArray());
        }

        private static void SplitTarget(string target, out string command, out Dictionary<string, string> args) {
            args = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int q = target.IndexOf('?');
            string path = q >= 0 ? target.Substring(0, q) : target;
            if (q >= 0) {
                ParseQuery(target.Substring(q + 1), args);
            }

            command = Uri.UnescapeDataString(path.Trim('/'));
            if (command.Length == 0) {
                command = "help";
            }
        }

        private static void ParseQuery(string query, Dictionary<string, string> into) {
            foreach (string pair in query.Split('&')) {
                if (pair.Length == 0) {
                    continue;
                }

                int eq = pair.IndexOf('=');
                string key = Decode(eq >= 0 ? pair.Substring(0, eq) : pair);
                string value = eq >= 0 ? Decode(pair.Substring(eq + 1)) : "";
                into[key] = value;
            }
        }

        private static string Decode(string s) => Uri.UnescapeDataString(s.Replace('+', ' '));

        private static void Write(Stream stream, int status, string contentType, string body) {
            byte[] payload = Encoding.UTF8.GetBytes(body ?? "");
            string reason = status switch {
                200 => "OK",
                400 => "Bad Request",
                404 => "Not Found",
                504 => "Gateway Timeout",
                _ => "Error"
            };

            string head = $"HTTP/1.1 {status} {reason}\r\nContent-Type: {contentType}\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n";
            byte[] headBytes = Encoding.ASCII.GetBytes(head);
            stream.Write(headBytes, 0, headBytes.Length);
            stream.Write(payload, 0, payload.Length);
            stream.Flush();
        }
    }
}
#endif
