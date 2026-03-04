using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Melozing.Editor
{
    /// <summary>
    /// UDP channel between Unity and Antigravity IDE.
    /// Forwards Debug.Log/Warning/Error and handles Play/Stop/Pause commands.
    /// Port = 56000 + (PID % 1000) + 2
    /// </summary>
    [InitializeOnLoad]
    internal static class AntigravityUnityIntegration
    {
        private const string MSG_PING = "Ping", MSG_PONG = "Pong";
        private const string MSG_PLAY = "Play", MSG_STOP = "Stop";
        private const string MSG_PAUSE = "Pause", MSG_UNPAUSE = "Unpause";
        private const string MSG_REFRESH = "Refresh", MSG_VERSION = "Version";
        private const string MSG_PROJECT_PATH = "ProjectPath";
        private const string MSG_LOG = "Log", MSG_LOG_WARN = "LogWarning", MSG_LOG_ERR = "LogError";

        private static UdpClient _server;
        private static readonly object _lock = new object();
        private static readonly Queue<(IPEndPoint ep, string raw)> _incoming = new();
        private static readonly Dictionary<string, (IPEndPoint ep, double t)> _clients = new();

        static AntigravityUnityIntegration() => RunNext(Init);

        private static void Init()
        {
            int port = MsgPort();
            try
            {
                _server = new UdpClient();
                _server.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _server.Client.Bind(new IPEndPoint(IPAddress.Loopback, port));
                _server.BeginReceive(OnReceive, null);
                Debug.Log($"[Antigravity] Messaging on port {port}. Debug logs will be forwarded to Antigravity.");
            }
            catch (SocketException ex)
            {
                Debug.LogWarning($"[Antigravity] Cannot bind UDP port {port}: {ex.Message}");
                return;
            }
            EditorApplication.update += OnUpdate;
            Application.logMessageReceivedThreaded += OnLog;
#if UNITY_EDITOR_WIN
            AppDomain.CurrentDomain.DomainUnload += (_, __) => Shutdown();
#endif
        }

        private static void OnReceive(IAsyncResult ar)
        {
            try
            {
                if (_server == null) return;
                var ep = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = _server.EndReceive(ar, ref ep);
                if (data?.Length > 0) lock (_lock) _incoming.Enqueue((ep, Encoding.UTF8.GetString(data)));
                _server?.BeginReceive(OnReceive, null);
            }
            catch (ObjectDisposedException) { } catch (SocketException) { }
            catch (Exception ex) { Debug.LogWarning($"[Antigravity] Receive: {ex.Message}"); }
        }

        private static void OnUpdate()
        {
            (IPEndPoint ep, string raw)[] batch;
            lock (_lock) { if (_incoming.Count == 0) return; batch = _incoming.ToArray(); _incoming.Clear(); }
            foreach (var (ep, raw) in batch) Process(ep, raw);

            double now = EditorApplication.timeSinceStartup;
            var old = new List<string>();
            foreach (var kv in _clients) if (now - kv.Value.t > 10) old.Add(kv.Key);
            foreach (var k in old) _clients.Remove(k);
        }

        private static void Process(IPEndPoint ep, string raw)
        {
            _clients[ep.ToString()] = (ep, EditorApplication.timeSinceStartup);
            int sep = raw.IndexOf('|');
            string type = sep >= 0 ? raw[..sep] : raw.Trim();
            switch (type)
            {
                case MSG_PING:    Send(ep, $"{MSG_PONG}|"); break;
                case MSG_VERSION: Send(ep, $"{MSG_VERSION}|{PkgVersion()}"); break;
                case MSG_PROJECT_PATH:
                    Send(ep, $"{MSG_PROJECT_PATH}|{System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."))}");
                    break;
                case MSG_PLAY:    Shutdown(); EditorApplication.isPlaying = true; break;
                case MSG_STOP:    EditorApplication.isPlaying = false; break;
                case MSG_PAUSE:   EditorApplication.isPaused  = true; break;
                case MSG_UNPAUSE: EditorApplication.isPaused  = false; break;
                case MSG_REFRESH:
                    if (EditorPrefs.GetBool("kAutoRefresh", true)) RunNext(AssetDatabase.Refresh);
                    break;
            }
        }

        private static void OnLog(string msg, string stack, LogType t)
        {
            if (_clients.Count == 0) return;
            string type = t switch { LogType.Warning => MSG_LOG_WARN, LogType.Error or LogType.Assert or LogType.Exception => MSG_LOG_ERR, _ => MSG_LOG };
            string payload = $"{type}|{msg}" + (string.IsNullOrEmpty(stack) ? "" : $"\n{stack}");
            foreach (var kv in _clients) Send(kv.Value.ep, payload);
        }

        private static void Send(IPEndPoint ep, string msg)
        {
            try { byte[] d = Encoding.UTF8.GetBytes(msg); _server?.Send(d, d.Length, ep); }
            catch (Exception ex) { Debug.LogWarning($"[Antigravity] Send: {ex.Message}"); }
        }

        private static void Shutdown()
        {
            EditorApplication.update -= OnUpdate;
            Application.logMessageReceivedThreaded -= OnLog;
            try { _server?.Close(); } catch { }
            _server = null;
        }

        private static int MsgPort() => 56000 + (System.Diagnostics.Process.GetCurrentProcess().Id % 1000) + 2;

        public static int GetMessagingPort() => MsgPort();
        public static int GetDebuggingPort()  => MsgPort() - 2;

        private static string PkgVersion()
        {
            try { return UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(AntigravityUnityIntegration).Assembly)?.version ?? "unknown"; }
            catch { return "unknown"; }
        }

        private static void RunNext(Action a)
        {
            EditorApplication.CallbackFunction cb = null;
            cb = () => { EditorApplication.update -= cb; a(); };
            EditorApplication.update += cb;
        }
    }
}
