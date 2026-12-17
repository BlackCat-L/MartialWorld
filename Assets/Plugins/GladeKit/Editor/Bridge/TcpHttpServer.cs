using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace GladeAgenticAI.Bridge
{
    /// <summary>
    /// Minimal TCP HTTP server using raw Socket with SO_REUSEADDR.
    /// Mono's HttpListener / TcpListener wrappers do not reliably release
    /// ports across domain reloads — raw Socket.Close(0) does.
    /// </summary>
    public class TcpHttpServer : IDisposable
    {
        private Socket _listenSocket;
        private Thread _acceptThread;
        private volatile bool _running;
        private readonly int _port;
        private readonly Queue<HttpCtx> _queue = new Queue<HttpCtx>();
        private readonly object _queueLock = new object();
        private readonly HashSet<Socket> _connections = new HashSet<Socket>();
        private readonly object _connectionsLock = new object();

        public bool IsRunning => _running;
        public int Port => _port;

        public TcpHttpServer(int port) { _port = port; }

        public void Start()
        {
            if (_running) return;
            _listenSocket = new Socket(AddressFamily.InterNetwork,
                SocketType.Stream, ProtocolType.Tcp);
#if UNITY_EDITOR_OSX
            // macOS needs SO_REUSEADDR to rebind quickly after close.
            _listenSocket.SetSocketOption(SocketOptionLevel.Socket,
                SocketOptionName.ReuseAddress, true);
#endif
            _listenSocket.Bind(new IPEndPoint(IPAddress.Loopback, _port));
            _listenSocket.Listen(128);
            _running = true;
            _acceptThread = new Thread(AcceptLoop)
            { IsBackground = true, Name = "GladeKitHTTP" };
            _acceptThread.Start();
        }

        public void Stop()
        {
            _running = false;
            try { _listenSocket?.Close(0); } catch { }
            _listenSocket = null;
            Thread.Sleep(200);
            if (_acceptThread != null && _acceptThread != Thread.CurrentThread)
                _acceptThread.Join(2000);
            _acceptThread = null;
            Socket[] conns;
            lock (_connectionsLock)
            {
                conns = new Socket[_connections.Count];
                _connections.CopyTo(conns);
                _connections.Clear();
            }
            foreach (var s in conns) { try { s.Close(0); } catch { } }
            lock (_queueLock)
            {
                while (_queue.Count > 0) _queue.Dequeue()?.Dispose();
            }
        }

        public bool TryDequeue(out HttpCtx ctx)
        {
            lock (_queueLock)
            {
                if (_queue.Count > 0) { ctx = _queue.Dequeue(); return true; }
            }
            ctx = null;
            return false;
        }

        public void Dispose() => Stop();

        private void AcceptLoop()
        {
            while (_running && _listenSocket != null)
            {
                Socket client;
                try { client = _listenSocket.Accept(); }
                catch (SocketException) { break; }
                catch (ObjectDisposedException) { break; }
                if (client == null) continue;
                client.ReceiveTimeout = 15000;
                client.SendTimeout = 15000;
                lock (_connectionsLock) { _connections.Add(client); }
                ThreadPool.QueueUserWorkItem(HandleClient, client);
            }
        }

        private void HandleClient(object state)
        {
            var client = (Socket)state;
            try
            {
                var ctx = Parse(client);
                if (ctx != null)
                    lock (_queueLock) { _queue.Enqueue(ctx); }
                else
                    try { client.Close(0); } catch { }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GladeKit] HandleClient: {ex.GetType().Name} {ex.Message}");
                try { client.Close(0); } catch { }
            }
            finally
            {
                lock (_connectionsLock) { _connections.Remove(client); }
            }
        }

        private static HttpCtx Parse(Socket client)
        {
            var buf = new byte[8192];
            int total = 0, headerEnd = -1;
            while (total < buf.Length && headerEnd < 0)
            {
                int n;
                try { n = client.Receive(buf, total, buf.Length - total, SocketFlags.None); }
                catch { return null; }
                if (n <= 0) return null;
                int prev = total; total += n;
                for (int i = Math.Max(0, prev - 3); i <= total - 4; i++)
                    if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n')
                    { headerEnd = i; break; }
            }
            if (headerEnd < 0) return null;
            string headerText = Encoding.UTF8.GetString(buf, 0, headerEnd);
            string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0) return null;
            string[] parts = lines[0].Split(' ');
            if (parts.Length < 2) return null;
            string method = parts[0].ToUpperInvariant(), url = parts[1];
            string path, qs = "";
            int queryIndex = url.IndexOf('?');
            if (queryIndex >= 0) { path = url.Substring(0, queryIndex); if (queryIndex + 1 < url.Length) qs = url.Substring(queryIndex + 1); }
            else path = url;
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            { int ci = lines[i].IndexOf(':'); if (ci > 0) headers[lines[i].Substring(0, ci).Trim()] = lines[i].Substring(ci + 1).Trim(); }
            byte[] body = null;
            if (headers.TryGetValue("Content-Length", out string cl) && int.TryParse(cl, out int bodyLen) && bodyLen > 0)
            {
                body = new byte[bodyLen];
                int trailing = total - (headerEnd + 4);
                if (trailing > 0) Buffer.BlockCopy(buf, headerEnd + 4, body, 0, Math.Min(trailing, bodyLen));
                int off = trailing;
                while (off < bodyLen)
                { try { int n = client.Receive(body, off, bodyLen - off, SocketFlags.None); if (n <= 0) break; off += n; } catch { break; } }
            }
            return new HttpCtx(client, method, path, qs, headers, body);
        }
    }

    public class HttpCtx : IDisposable
    {
        private readonly Socket _sock;
        public string Method { get; }
        public string Path { get; }
        public string QueryString { get; }
        public Dictionary<string, string> Headers { get; }
        public byte[] Body { get; }

        internal HttpCtx(Socket sock, string method, string path, string qs,
            Dictionary<string, string> headers, byte[] body)
        { _sock = sock; Method = method; Path = path; QueryString = qs; Headers = headers; Body = body; }

        public string ReadBody() => Body != null ? Encoding.UTF8.GetString(Body) : "";
        public string GetQuery(string key)
        {
            if (string.IsNullOrEmpty(QueryString)) return null;
            string sk = key + "=";
            foreach (string p in QueryString.Split('&'))
                if (p.StartsWith(sk, StringComparison.OrdinalIgnoreCase)) return p.Substring(sk.Length);
            return null;
        }

        public void Respond(int statusCode, string body)
        {
            try
            {
                byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
                string header = $"HTTP/1.1 {statusCode} {StatusText(statusCode)}\r\n" +
                    "Content-Type: application/json\r\nContent-Length: " + bodyBytes.Length + "\r\n" +
                    "Access-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
                    "Access-Control-Allow-Headers: Content-Type\r\nConnection: close\r\n\r\n";
                byte[] headerBytes = Encoding.UTF8.GetBytes(header);
                byte[] all = new byte[headerBytes.Length + bodyBytes.Length];
                Buffer.BlockCopy(headerBytes, 0, all, 0, headerBytes.Length);
                Buffer.BlockCopy(bodyBytes, 0, all, headerBytes.Length, bodyBytes.Length);
                SendAll(all);
            }
            catch (Exception e)
            { Debug.LogError($"[GladeKit] Respond failed: {e.GetType().Name} {e.Message}"); }
            finally { try { _sock.Close(0); } catch { } }
        }

        private void SendAll(byte[] data)
        {
            int sent = 0;
            while (sent < data.Length)
            {
                int n = _sock.Send(data, sent, data.Length - sent, SocketFlags.None);
                if (n <= 0) throw new Exception("Send returned 0");
                sent += n;
            }
        }

        public void Ok(string body) => Respond(200, body);
        public void Error(int code, string msg) => Respond(code, JsonUtility.ToJson(new ErrorPayload { error = msg }));
        [Serializable] private class ErrorPayload { public string error; }

        public void PreflightOk()
        {
            try
            {
                string hdr = "HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\n" +
                    "Access-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
                    "Access-Control-Allow-Headers: Content-Type\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
                SendAll(Encoding.UTF8.GetBytes(hdr));
            }
            catch { }
            finally { try { _sock.Close(0); } catch { } }
        }

        public void Dispose() { try { _sock.Close(0); } catch { } }

        private static string StatusText(int code)
        {
            switch (code) { case 200: return "OK"; case 400: return "Bad Request"; case 404: return "Not Found"; case 500: return "Internal Server Error"; default: return ""; }
        }
    }
}
