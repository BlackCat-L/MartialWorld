using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using GladeAgenticAI.Services;
using GladeAgenticAI.Bridge;
using GladeAgenticAI.Core.Tools;

namespace GladeAgenticAI.Bridge
{
    /// <summary>
    /// Bridge server for AI clients to control Unity.  Uses a custom TCP-based
    /// HTTP server (TcpHttpServer) because Mono's HttpListener does not release
    /// its port across domain reloads on Windows.
    /// </summary>
    [InitializeOnLoad]
    public static class UnityBridgeServer
    {
        private static TcpHttpServer _server;
        private static volatile bool _isRunning;
        private static DateTime _lastRequestTime = DateTime.MinValue;

        private const double ConnectionTimeoutSeconds = 10.0;
        private const int Port = 8768;
        public static readonly string BaseUrl = $"http://127.0.0.1:{Port}/";

        private static int _compilationCount;
        private static int _toolCallCount;
        private static string _lastToolCalled;

        // Console error dedup
        private static readonly List<ConsoleLogEvent> _pendingLogEvents = new List<ConsoleLogEvent>();
        private static readonly Dictionary<string, int> _logDedupCounts = new Dictionary<string, int>();
        private const int MaxPendingLogEvents = 50;

        private struct ConsoleLogEvent
        {
            public string message;
            public string stackTrace;
            public string logType;
            public double timestamp;
        }

        public static bool IsRunning => _isRunning;
        public static int ToolCallCount => _toolCallCount;
        public static string LastToolCalled => _lastToolCalled;
        public static DateTime LastRequestTime => _lastRequestTime;

        // Named mutex: ensures only the FIRST domain that initializes within
        // the Unity process ever starts the bridge.  Child/splash domains that
        // load later see the mutex already exists and skip StartServer.
        private static readonly bool _isBridgeOwner;

        static UnityBridgeServer()
        {
            bool createdNew;
            var mutex = new System.Threading.Mutex(true,
                "Global\\GladeKitUnityBridge_" + System.Diagnostics.Process.GetCurrentProcess().Id,
                out createdNew);
            _isBridgeOwner = createdNew;
            if (!createdNew)
            {
                mutex.Dispose();
                return;
            }

            EditorApplication.update += ProcessRequests;
            CompilationPipeline.compilationFinished -= OnCompilationFinished;
            CompilationPipeline.compilationFinished += OnCompilationFinished;
            Application.logMessageReceivedThreaded -= OnLogMessageReceived;
            Application.logMessageReceivedThreaded += OnLogMessageReceived;
            EditorApplication.quitting -= OnEditorQuitting;
            EditorApplication.quitting += OnEditorQuitting;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorApplication.delayCall += StartServer;
        }

        [MenuItem("Window/GladeKit/Check Status")]
        public static void CheckServerStatus() => GladeKitMCPWindow.ShowWindow();

        public static void StartServer()
        {
            if (!_isBridgeOwner) return;
            if (_isRunning) return;

            // Try ports in order: primary → upward → downward.
            var candidates = new List<int>();
            candidates.Add(Port);                    // 8768
            candidates.Add(Port + 1);                // 8769
            candidates.Add(Port - 1);                // 8767
            candidates.Add(Port - 2);                // 8766
            candidates.Add(Port - 3);                // 8765

            foreach (int candidate in candidates)
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        _server = new TcpHttpServer(candidate);
                        _server.Start();
                        _isRunning = true;
                        Debug.Log($"[UnityBridge] ✅ Server started on http://127.0.0.1:{candidate}/" +
                            (candidate != Port ? "(fallback)" : ""));
                        string portFile = System.IO.Path.Combine(
                            System.IO.Path.GetTempPath(), "gladekit_bridge_port.txt");
                        try { System.IO.File.WriteAllText(portFile, candidate.ToString()); } catch { }
                        return;
                    }
                    catch (Exception e)
                    {
                        try { _server?.Stop(); } catch { }
                        _server = null;
                        if (attempt < 2)
                        {
                            System.Threading.Thread.Sleep(200);
                        }
                    }
                }
                Debug.LogWarning($"[UnityBridge] Port {candidate} unavailable, trying next...");
            }

            Debug.LogError($"[UnityBridge] Failed to start on any candidate port.");
            _isRunning = false;
        }

        public static void StopServer()
        {
            _isRunning = false;
            try { _server?.Stop(); } catch { }
            _server = null;
        }

        public static void ForceRestart() { StopServer(); StartServer(); }

        private static void OnEditorQuitting() => StopServer();
        private static void OnBeforeAssemblyReload() => StopServer();

        private static void OnCompilationFinished(object obj) { _compilationCount++; }

        private static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            string dedupKey = condition;
            string logTypeName = type.ToString();
            double ts = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
            EditorApplication.delayCall += () =>
            {
                lock (_pendingLogEvents)
                {
                    if (_logDedupCounts.TryGetValue(dedupKey, out int count))
                    { _logDedupCounts[dedupKey] = count + 1; return; }
                    _logDedupCounts[dedupKey] = 1;
                    if (_pendingLogEvents.Count >= MaxPendingLogEvents) return;
                    _pendingLogEvents.Add(new ConsoleLogEvent
                    {
                        message = condition,
                        stackTrace = stackTrace,
                        logType = logTypeName,
                        timestamp = ts,
                    });
                }
            };
        }

        // ── Main thread processing ─────────────────────────────────────

        private static void ProcessRequests()
        {
            if (!_isRunning || _server == null) return;
            while (_server.TryDequeue(out var ctx))
            {
                _lastRequestTime = DateTime.Now;
                HandleRequest(ctx);
                ctx.Dispose();
            }
        }

        public static bool IsConnected()
        {
            if (!_isRunning) return false;
            if (_lastRequestTime == DateTime.MinValue) return false;
            return (DateTime.Now - _lastRequestTime).TotalSeconds < ConnectionTimeoutSeconds;
        }

        // ── Router ─────────────────────────────────────────────────────

        private static void HandleRequest(HttpCtx ctx)
        {
            if (ctx.Method == "OPTIONS") { ctx.PreflightOk(); return; }

            string path = ctx.Path;
            try
            {
                string method = ctx.Method;
                if (path == "/api/health" && method == "GET") HandleHealth(ctx);
                else if (path == "/api/compilation/status" && method == "GET") HandleCompilationStatus(ctx);
                else if (path == "/api/tools/execute" && method == "POST") HandleToolExecute(ctx);
                else if (path == "/api/batch" && method == "POST") HandleBatchExecute(ctx);
                else if (path == "/api/context/gather" && method == "POST") HandleContextGather(ctx);
                else if (path == "/api/scripts/list" && method == "GET") HandleScriptList(ctx);
                else if (path == "/api/scripts/content" && method == "POST") HandleScriptContent(ctx);
                else if (path == "/api/settings" && method == "POST") HandleSettings(ctx);
                else if (path == "/api/assets/list" && method == "GET") HandleAssetList(ctx);
                else if (path == "/api/file/backup" && method == "POST") HandleFileBackup(ctx);
                else if (path == "/api/gameobject/backup" && method == "POST") HandleGameObjectBackup(ctx);
                else if (path == "/api/backup/exists" && method == "POST") HandleBackupExists(ctx);
                else if (path == "/api/turn/revert" && method == "POST") HandleTurnRevert(ctx);
                else if (path == "/api/turn/accept" && method == "POST") HandleTurnAccept(ctx);
                else if (path == "/api/errors/context" && method == "GET") HandleGetErrorContext(ctx);
                else if (path == "/api/console/events" && method == "GET") HandleConsoleEvents(ctx);
                else if (path == "/api/tools/list" && method == "GET") HandleToolsList(ctx);
                else ctx.Error(404, "Not Found");
            }
            catch (Exception e)
            {
                Debug.LogError($"[UnityBridge] Error handling request: {e}");
                ctx.Error(500, $"Internal Server Error: {e.Message}");
            }
        }

        // ── API handlers ───────────────────────────────────────────────

        private static void HandleHealth(HttpCtx ctx)
        {
            var data = new HealthResponse
            {
                status = "ok",
                unityVersion = Application.unityVersion,
                projectName = Application.productName,
                projectPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                isCompiling = EditorApplication.isCompiling
            };
            SendJson(ctx, data);
        }

        private static void HandleCompilationStatus(HttpCtx ctx)
        {
            SendJson(ctx, new CompilationStatusResponse
            {
                isCompiling = EditorApplication.isCompiling,
                status = EditorApplication.isCompiling ? "compiling" : "idle",
                compilationCount = _compilationCount
            });
        }

        private static void HandleToolsList(HttpCtx ctx)
        {
            try
            {
                var registry = new ToolRegistry();
                SendJson(ctx, new ToolsListResponse { success = true, toolNames = registry.GetAllToolNames().ToArray(), error = null });
            }
            catch (Exception e) { SendJson(ctx, new ToolsListResponse { success = false, toolNames = new string[0], error = e.Message }); }
        }

        private static void HandleToolExecute(HttpCtx ctx)
        {
            try
            {
                string body = ctx.ReadBody();
                var req = JsonUtility.FromJson<ToolExecuteRequest>(body);
                if (string.IsNullOrEmpty(req.toolName)) { ctx.Error(400, "toolName is required"); return; }
                if (string.IsNullOrEmpty(req.arguments)) req.arguments = "{}";
                if (EditorApplication.isCompiling)
                {
                    SendJson(ctx, new ToolExecuteResponse { success = false, result = "", requiresCompilation = true, error = "Unity is currently compiling." });
                    return;
                }
                string result = ToolExecutor.ExecuteTool(req.toolName, req.arguments);
                _toolCallCount++; _lastToolCalled = req.toolName;
                bool needsComp = ToolRequiresCompilation(req.toolName);
                SendJson(ctx, new ToolExecuteResponse { success = true, result = result, requiresCompilation = needsComp, compilationCount = needsComp ? _compilationCount : -1, error = null });
            }
            catch (Exception e) { SendJson(ctx, new ToolExecuteResponse { success = false, result = "", requiresCompilation = false, error = e.Message }); }
        }

        private static void HandleBatchExecute(HttpCtx ctx)
        {
            try
            {
                string body = ctx.ReadBody();
                var req = JsonUtility.FromJson<BatchExecuteRequest>(body);
                if (req.calls == null || req.calls.Length == 0) { ctx.Error(400, "calls array is required"); return; }
                if (req.calls.Length > 50) { ctx.Error(400, "Maximum 50 tool calls per batch"); return; }
                if (EditorApplication.isCompiling) { SendJson(ctx, new BatchExecuteResponse { success = false, results = new BatchToolResult[0], error = "Unity is currently compiling." }); return; }
                var results = new BatchToolResult[req.calls.Length];
                for (int i = 0; i < req.calls.Length; i++)
                {
                    var call = req.calls[i];
                    var tr = new BatchToolResult { toolName = call.toolName };
                    if (string.IsNullOrEmpty(call.toolName)) { tr.success = false; tr.error = "toolName is required"; results[i] = tr; continue; }
                    string args = string.IsNullOrEmpty(call.arguments) ? "{}" : call.arguments;
                    try { tr.result = ToolExecutor.ExecuteTool(call.toolName, args); tr.success = true; tr.requiresCompilation = ToolRequiresCompilation(call.toolName); _toolCallCount++; _lastToolCalled = call.toolName; }
                    catch (Exception e) { tr.success = false; tr.error = e.Message; }
                    results[i] = tr;
                }
                SendJson(ctx, new BatchExecuteResponse { success = true, results = results, error = null });
            }
            catch (Exception e) { SendJson(ctx, new BatchExecuteResponse { success = false, results = new BatchToolResult[0], error = e.Message }); }
        }

        private static void HandleContextGather(HttpCtx ctx)
        {
            try
            {
                string body = ctx.ReadBody();
                var req = JsonUtility.FromJson<ContextGatherRequest>(body);
                var options = new UnityContextGatherer.ContextOptions
                {
                    includeProjectInfo = req.includeProjectInfo, includeSelection = req.includeSelection,
                    includeSceneSummary = req.includeSceneSummary, includeSceneHierarchy = req.includeSceneHierarchy,
                    includeScriptsList = req.includeScriptsList, includeScriptsContent = req.includeScriptsContent,
                    includePackages = req.includePackages, includeErrors = req.includeErrors,
                    includeCameras = req.includeCameras, sceneMaxDepth = req.sceneMaxDepth, maxScriptBytes = req.maxScriptBytes
                };
                var data = UnityContextGatherer.GatherRawData(options);
                SendJson(ctx, new ContextGatherResponse { success = true, projectHash = UnityContextGatherer.GetProjectHash(), context = JsonUtility.ToJson(data), error = null });
            }
            catch (Exception e) { SendJson(ctx, new ContextGatherResponse { success = false, projectHash = "", context = "", error = e.Message }); }
        }

        private static void HandleScriptList(HttpCtx ctx)
        {
            try
            {
                var scripts = new List<ScriptInfo>();
                foreach (var guid in AssetDatabase.FindAssets("t:MonoScript"))
                {
                    string fp = AssetDatabase.GUIDToAssetPath(guid);
                    if (fp.StartsWith("Packages/") || fp.EndsWith(".meta")) continue;
                    scripts.Add(new ScriptInfo { path = fp.StartsWith("Assets/") ? fp.Substring(7) : fp, name = Path.GetFileNameWithoutExtension(fp), fullPath = fp });
                }
                SendJson(ctx, new ScriptListResponse { success = true, scripts = scripts.ToArray(), error = null });
            }
            catch (Exception e) { SendJson(ctx, new ScriptListResponse { success = false, scripts = new ScriptInfo[0], error = e.Message }); }
        }

        private static void HandleScriptContent(HttpCtx ctx)
        {
            try
            {
                var req = JsonUtility.FromJson<ScriptContentRequest>(ctx.ReadBody());
                var items = new List<ScriptContentItem>();
                if (req.paths != null)
                {
                    foreach (var p in req.paths)
                    {
                        var item = new ScriptContentItem { path = p, name = Path.GetFileNameWithoutExtension(p), success = false };
                        try
                        {
                            string fp = p.StartsWith("Assets/") ? p : "Assets/" + p;
                            string ap = Path.Combine(Application.dataPath, "..", fp);
                            if (File.Exists(ap)) { item.content = File.ReadAllText(ap); item.success = true; }
                            else item.error = "File not found";
                        }
                        catch (Exception e) { item.error = e.Message; }
                        items.Add(item);
                    }
                }
                SendJson(ctx, new ScriptContentResponse { success = true, scripts = items.ToArray(), error = null });
            }
            catch (Exception e) { SendJson(ctx, new ScriptContentResponse { success = false, scripts = new ScriptContentItem[0], error = e.Message }); }
        }

        private static void HandleAssetList(HttpCtx ctx)
        {
            try
            {
                string tf = ctx.GetQuery("type");
                var assets = new List<AssetInfo>();
                foreach (var guid in AssetDatabase.FindAssets(string.IsNullOrEmpty(tf) ? "t:Object" : $"t:{tf}"))
                {
                    string fp = AssetDatabase.GUIDToAssetPath(guid);
                    if (fp.StartsWith("Packages/") || fp.EndsWith(".meta") || fp.EndsWith(".cs")) continue;
                    assets.Add(new AssetInfo { path = fp.StartsWith("Assets/") ? fp.Substring(7) : fp, name = Path.GetFileNameWithoutExtension(fp), type = AssetDatabase.GetMainAssetTypeAtPath(fp)?.Name ?? "Object", fullPath = fp });
                }
                SendJson(ctx, new AssetListResponse { success = true, assets = assets.ToArray(), error = null });
            }
            catch (Exception e) { SendJson(ctx, new AssetListResponse { success = false, assets = new AssetInfo[0], error = e.Message }); }
        }

        private static void HandleGetErrorContext(HttpCtx ctx)
        {
            try { SendJson(ctx, new ErrorContextResponse { success = true, errorContext = ErrorTracker.GetAllErrorContext(), error = null }); }
            catch (Exception e) { SendJson(ctx, new ErrorContextResponse { success = false, errorContext = "", error = e.Message }); }
        }

        private static void HandleConsoleEvents(HttpCtx ctx)
        {
            List<ConsoleLogEvent> snapshot;
            lock (_pendingLogEvents) { snapshot = new List<ConsoleLogEvent>(_pendingLogEvents); _pendingLogEvents.Clear(); _logDedupCounts.Clear(); }
            var events = new List<object>();
            foreach (var evt in snapshot) events.Add(new { message = evt.message, stackTrace = evt.stackTrace, logType = evt.logType, timestamp = evt.timestamp });
            SendJson(ctx, new { events });
        }

        private static void HandleFileBackup(HttpCtx ctx)
        {
            try
            {
                var req = JsonUtility.FromJson<FileBackupRequest>(ctx.ReadBody());
                if (string.IsNullOrEmpty(req.filePath) || string.IsNullOrEmpty(req.turnId)) { ctx.Error(400, "filePath and turnId are required"); return; }
                string fp = req.filePath.StartsWith("Assets/") ? req.filePath : "Assets/" + req.filePath;
                if (!File.Exists(fp)) { ctx.Error(400, $"File not found: {fp}"); return; }
                string bd = Path.Combine(".gladekit-backups", $"turn-{req.turnId}", "files");
                string bp = Path.Combine(bd, fp.Replace("Assets/", ""));
                Directory.CreateDirectory(Path.GetDirectoryName(bp));
                File.Copy(fp, bp, true);
                string meta = fp + ".meta"; if (File.Exists(meta)) File.Copy(meta, bp + ".meta", true);
                SendJson(ctx, new FileBackupResponse { success = true, backupPath = bp, error = null });
            }
            catch (Exception e) { SendJson(ctx, new FileBackupResponse { success = false, backupPath = "", error = e.Message }); }
        }

        private static void HandleGameObjectBackup(HttpCtx ctx)
        {
            try
            {
                var req = JsonUtility.FromJson<GameObjectBackupRequest>(ctx.ReadBody());
                if (string.IsNullOrEmpty(req.gameObjectPath) || string.IsNullOrEmpty(req.turnId)) { ctx.Error(400, "gameObjectPath and turnId are required"); return; }
                var obj = ToolUtils.FindGameObjectByPath(req.gameObjectPath);
                if (obj == null) { ctx.Error(400, $"GameObject not found: {req.gameObjectPath}"); return; }
                SendJson(ctx, new GameObjectBackupResponse { success = true, backupPath = GameObjectStateBackup.SaveState(obj, req.turnId), error = null });
            }
            catch (Exception e) { SendJson(ctx, new GameObjectBackupResponse { success = false, backupPath = "", error = e.Message }); }
        }

        private static void HandleBackupExists(HttpCtx ctx)
        {
            try
            {
                var req = JsonUtility.FromJson<BackupExistsRequest>(ctx.ReadBody());
                if (req == null || req.paths == null) { ctx.Error(400, "paths array is required"); return; }
                var ex = new List<string>();
                foreach (var rp in req.paths) { if (!string.IsNullOrEmpty(rp) && File.Exists(rp.Replace('\\', '/'))) ex.Add(rp); }
                SendJson(ctx, new BackupExistsResponse { success = true, existingPaths = ex.ToArray(), error = null });
            }
            catch (Exception e) { SendJson(ctx, new BackupExistsResponse { success = false, existingPaths = new string[0], error = e.Message }); }
        }

        private static void HandleTurnRevert(HttpCtx ctx)
        {
            try
            {
                var req = JsonUtility.FromJson<TurnRevertRequest>(ctx.ReadBody());
                int fr = 0, fd = 0, gr = 0, gd = 0;
                if (req.fileChanges != null)
                {
                    for (int i = req.fileChanges.Length - 1; i >= 0; i--)
                    {
                        var ch = req.fileChanges[i];
                        if (ch.changeType == "created") { string np = ch.filePath.Replace('\\', '/'); if (File.Exists(np)) { File.Delete(np); string mp = np + ".meta"; if (File.Exists(mp)) File.Delete(mp); fd++; } }
                        else if ((ch.changeType == "modified" || ch.changeType == "deleted") && !string.IsNullOrEmpty(ch.backupPath) && File.Exists(ch.backupPath))
                        { Directory.CreateDirectory(Path.GetDirectoryName(ch.filePath)); File.Copy(ch.backupPath, ch.filePath, true); string mb = ch.backupPath + ".meta", mp = ch.filePath + ".meta"; if (File.Exists(mb)) File.Copy(mb, mp, true); fr++; }
                    }
                }
                if (req.gameObjectChanges != null)
                {
                    for (int i = req.gameObjectChanges.Length - 1; i >= 0; i--)
                    {
                        var ch = req.gameObjectChanges[i];
                        if (ch.changeType == "created") { var o = ToolUtils.FindGameObjectByPath(ch.gameObjectPath); if (o != null) { UnityEngine.Object.DestroyImmediate(o); gd++; } }
                        else if (ch.changeType == "modified" && !string.IsNullOrEmpty(ch.stateBackupPath)) { var s = GameObjectStateBackup.LoadState(ch.stateBackupPath); if (s != null) { var o = ToolUtils.FindGameObjectByPath(ch.gameObjectPath); if (o != null && GameObjectStateBackup.RestoreStateToGameObject(o, s) != null) gr++; } }
                        else if (ch.changeType == "deleted" && !string.IsNullOrEmpty(ch.stateBackupPath)) { var s = GameObjectStateBackup.LoadState(ch.stateBackupPath); if (s != null) { var r = new GameObject(s.name); if (GameObjectStateBackup.RestoreStateToGameObject(r, s) != null) gr++; else UnityEngine.Object.DestroyImmediate(r); } }
                    }
                }
                if (fr > 0 || fd > 0) AssetDatabase.Refresh();
                string bDir = Path.Combine(".gladekit-backups", $"turn-{req.turnId}"); if (Directory.Exists(bDir)) try { Directory.Delete(bDir, true); } catch { }
                string pbDir = Path.Combine("Assets", "Temp", "GladeKitBackups", $"turn-{req.turnId}"); if (Directory.Exists(pbDir)) try { Directory.Delete(pbDir, true); string mf = pbDir + ".meta"; if (File.Exists(mf)) File.Delete(mf); AssetDatabase.Refresh(); } catch { }
                SendJson(ctx, new TurnRevertResponse { success = true, message = $"Reverted: {fr} files restored, {fd} deleted, {gr} GOs restored, {gd} deleted", error = null, filesRestored = fr, filesDeleted = fd, gameObjectsRestored = gr, gameObjectsDeleted = gd });
            }
            catch (Exception e) { SendJson(ctx, new TurnRevertResponse { success = false, message = "", error = e.Message, filesRestored = 0, filesDeleted = 0, gameObjectsRestored = 0, gameObjectsDeleted = 0 }); }
        }

        private static void HandleTurnAccept(HttpCtx ctx)
        {
            try
            {
                var req = JsonUtility.FromJson<TurnAcceptRequest>(ctx.ReadBody());
                string bDir = Path.Combine(".gladekit-backups", $"turn-{req.turnId}"); if (Directory.Exists(bDir)) try { Directory.Delete(bDir, true); } catch { }
                string pbDir = Path.Combine("Assets", "Temp", "GladeKitBackups", $"turn-{req.turnId}"); if (Directory.Exists(pbDir)) try { Directory.Delete(pbDir, true); string mf = pbDir + ".meta"; if (File.Exists(mf)) File.Delete(mf); AssetDatabase.Refresh(); } catch { }
                SendJson(ctx, new TurnAcceptResponse { success = true, message = $"Accepted turn {req.turnId}", error = null });
            }
            catch (Exception e) { SendJson(ctx, new TurnAcceptResponse { success = false, message = "", error = e.Message }); }
        }

        private static void HandleSettings(HttpCtx ctx)
        {
            try
            {
                var settings = JsonUtility.FromJson<SettingsData>(ctx.ReadBody());
                if (settings.referenceDemoAssets.HasValue) EditorPrefs.SetBool("GladeAI.ReferenceDemoAssets", settings.referenceDemoAssets.Value);
                ctx.Ok("{\"success\":true}");
            }
            catch (Exception e) { ctx.Error(500, $"Internal error: {e.Message}"); }
        }

        [Serializable] private class SettingsData { public bool? referenceDemoAssets; }

        // ── Helpers ─────────────────────────────────────────────────────

        private static void SendJson(HttpCtx ctx, object obj) => ctx.Ok(JsonUtility.ToJson(obj));

        private static bool ToolRequiresCompilation(string toolName) =>
            toolName == "create_script" || toolName == "modify_script" || toolName == "add_component";
    }
}
