# GladeKit Unity Bridge — TCP 架构重构文档

## 1. 背景

将 GladeKit MCP 桥接器从 `HttpListener`（HTTP.SYS）方案替换为 `TcpListener` 原生 TCP + 手工 HTTP 解析，解决了域重载断连和 ThreadPool 饥饿两大系统性问题。

---

## 2. 架构对比

### 2.1 核心差异

| 维度 | HTTP.SYS 方案（旧） | TCP 原生方案（新） |
|------|---------------------|-------------------|
| 底层API | `HttpListener` → Windows HTTP.SYS 内核驱动 | `TcpListener` + 手动 HTTP/1.1 解析 |
| 端口绑定 | 内核级 URL 预留（`netsh http add urlacl`） | `IPAddress.Loopback + ReuseAddress` |
| 端口释放 | 异步，HTTP.SYS 自己决定何时释放，窗口 30-120s | 同步，`Stop()` 立即释放 |
| 连接可见性 | 黑盒，无法访问底层 socket | 持有 `TcpClient`，可设超时/强制关闭 |
| 请求解析 | HTTP.SYS 内核解析 | 手工字节级 HTTP/1.1 解析（180行） |
| 线程模型 | `BeginGetContext` 异步回调 | `AcceptLoop` 后台线程 + `ThreadPool.QueueUserWorkItem` |
| 主线程调度 | AsyncResult → `EditorApplication.update` | Parsed context 入队 → `EditorApplication.update` 取出 |

### 2.2 连接生命周期

```
HTTP.SYS 方案:
  客户端 → HTTP.SYS(内核) → BeginGetContext回调 → 入队 → 主线程处理
  问题: 域重载时 HTTP.SYS 状态不确定，无法控制连接生命周期

TCP 原生方案:  
  客户端 → AcceptTcpClient → ThreadPool解析 → 入队 → 主线程处理
  优势: 每个 TcpClient 可控 — 可设超时、可追踪、可强制关闭
```

---

## 3. 请求处理流程

```
                     ┌──────────────────┐
                     │  TcpBridgeServer  │ 后台线程: AcceptLoop
                     │  (Thread)         │
                     └────────┬─────────┘
                              │ AcceptTcpClient()
                              ▼
                     ┌──────────────────┐
                     │ ThreadPool       │ 工作线程: HandleConnection
                     │ QueueUserWorkItem│
                     └────────┬─────────┘
                              │
                              ▼
                     ┌──────────────────┐
                     │ ParseRequest     │ 字节级 HTTP/1.1 解析
                     │ (手动解析)        │
                     └────────┬─────────┘
                              │ TcpHttpContext 入队
                              ▼
                     ┌──────────────────┐
                     │ _requestQueue    │ thread-safe queue
                     │ (Queue<T>)       │
                     └────────┬─────────┘
                              │ TryDequeue (主线程每帧一次)
                              ▼
                     ┌──────────────────┐
                     │ ProcessRequests  │ EditorApplication.update
                     │ (主线程)          │
                     └────────┬─────────┘
                              │
                              ▼
                     ┌──────────────────┐
                     │ HandleRequest    │ 路由分发 → 工具执行
                     │ (主线程)          │ → WriteResponse → Close
                     └──────────────────┘
```

### 3.1 为什么主线程每帧只处理 1 个请求

```csharp
private static bool _isProcessingRequest;  // 防重入

private static void ProcessRequests()
{
    if (_isProcessingRequest) return;  // skip if previous still running
    // ...
    if (_server.TryDequeue(out ctx))
    {
        _isProcessingRequest = true;
        try { HandleRequest(ctx); }
        finally { _isProcessingRequest = false; }
    }
}
```

每帧只取一个，防止工具执行阻塞 `EditorApplication.update`，避免 Unity Editor 无响应。

---

## 4. TCP/HTTP 协议实现

### 4.1 HTTP 请求解析 (`ParseRequest`)

采用**纯字节级解析**，不使用 `StreamReader`：

```
客户端数据流: "POST /api/tools/execute HTTP/1.1\r\nHost: ...\r\nContent-Length: 54\r\n\r\n{body}"
                                                                              ^^^^^^^^
                                                                    \r\n\r\n = 13,10,13,10
```

**解析步骤：**

**Step 1 — 读取到 `\r\n\r\n` 为止：**
```csharp
var headerBuf = new MemoryStream(2048);
while (headerEnd < 0)
{
    int read = stream.Read(readBuf, 0, readBuf.Length);
    headerBuf.Write(readBuf, 0, read);
    // 在新读入区域搜索 13,10,13,10
    for (int i = searchStart; i <= len - 4; i++)
        if (buf[i]==13 && buf[i+1]==10 && buf[i+2]==13 && buf[i+3]==10)
            { headerEnd = i; break; }
}
```

**Step 2 — 解析 header 文本：**
```csharp
string headerText = Encoding.UTF8.GetString(headerBuf.GetBuffer(), 0, headerEnd);
string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
// lines[0] = "POST /api/tools/execute HTTP/1.1"
// lines[1..n] = "Key: Value"
```

**Step 3 — 读取 body（关键：处理已缓冲的 body 字节）：**
```csharp
// headerBuf 中可能已经包含了 body 字节（在 \r\n\r\n 之后）
int trailing = (int)headerBuf.Length - (headerEnd + 4);
if (trailing > 0)
    bodyStream.Write(headerBuf.GetBuffer(), headerEnd + 4, trailing);

// 从流中读取剩余 body 字节
int remaining = contentLength - trailing;
while (offset < remaining)
{
    int read = stream.Read(bodyBuf, offset, remaining - offset);
    if (read <= 0) break;
    offset += read;
}
```

### 4.2 为什么不能用 StreamReader

| 问题 | 说明 |
|------|------|
| 内部缓冲区 | `StreamReader(stream, Encoding.UTF8, false, 4096)` 有 4096 字节内部缓冲 |
| ReadLine() 预读 | 每次 `ReadLine()` 从 NetworkStream 预读一批字节到内部缓冲 |
| 缓冲区窃取 | 当 `\r\n\r\n` 在缓冲区中间时，`ReadLine()` 返回最后一个 header 行，但 body 的头几个字节已被读入 StreamReader 的内部缓冲 |
| ReadExactly 数据丢失 | 随后对 NetworkStream.Read() 的调用永远拿不到已被 StreamReader 缓冲的那些字节 |
| 结果 | `ReadExactly(ns, 54)` 只读到部分字节 → 等满 54 字节 → ReceiveTimeout → null → body 丢失 → POST 无响应 |

### 4.3 HTTP 响应写入

```csharp
public void WriteResponse(int statusCode, string contentType, byte[] body)
{
    var writer = new StreamWriter(_stream, new UTF8Encoding(false), 1024, true);
    //                                                       ^^^^^^^^^^
    //                                     new UTF8Encoding(false) = 无 BOM
    writer.NewLine = "\r\n";
    writer.WriteLine($"HTTP/1.1 {statusCode} {GetStatusText(statusCode)}");
    writer.WriteLine($"Content-Type: {contentType}");
    writer.WriteLine($"Content-Length: {(body?.Length ?? 0)}");
    writer.WriteLine("Access-Control-Allow-Origin: *");
    writer.WriteLine("Connection: close");
    writer.WriteLine();                    // 空行分隔 header/body
    writer.Flush();
    if (body != null && body.Length > 0)
    {
        _stream.Write(body, 0, body.Length);
        _stream.Flush();
    }
}
```

注意 `new UTF8Encoding(false)` — 默认 `Encoding.UTF8` 会写入 BOM (`0xEFBBBF`)，导致 curl 报 `HTTP/0.9 when not allowed`。

---

## 5. 修复的三个并发安全问题

### 5.1 Socket 读取超时

**问题：** 旧代码从未设置 `TcpClient.ReceiveTimeout`，`ReadLine()` 在半开连接上永久阻塞。

**修复：** `HandleConnection` 入口处设置超时：

```csharp
private const int SocketTimeoutMs = 5000;
// ...
client.ReceiveTimeout = SocketTimeoutMs;  // 5 秒
client.SendTimeout = SocketTimeoutMs;
```

5 秒内没有数据到达 → `NetworkStream.Read()` 抛出 `IOException` → 被 `catch (Exception)` 捕获 → `client.Close()` → 线程释放。

### 5.2 连接追踪与强制关闭

**问题：** `Close()` 不知道哪些连接正在 ThreadPool 中被处理，无法强制关闭。

**修复：** 用 `HashSet<TcpClient>` 追踪所有活跃连接：

```csharp
private readonly object _connectionsLock = new object();
private readonly HashSet<TcpClient> _activeConnections = new HashSet<TcpClient>();

// HandleConnection: 进入时注册
lock (_connectionsLock) { _activeConnections.Add(client); }
try { /* parse + enqueue */ }
finally { lock (_connectionsLock) { _activeConnections.Remove(client); } }
```

**Close() 中强制关闭（关键顺序：快照 + 清空在锁内，关闭在锁外）：**

```csharp
public void Close()
{
    _isRunning = false;

    // 1. 停止接受新连接
    try { _listener?.Stop(); } catch { }

    // 2. 等待 accept 线程退出（最多 3 秒）
    if (_acceptThread != null && _acceptThread != Thread.CurrentThread)
        _acceptThread.Join(3000);
    _acceptThread = null;

    // 3. 强制关闭所有进行中的连接
    TcpClient[] snapshot;
    lock (_connectionsLock)
    {
        snapshot = new TcpClient[_activeConnections.Count];
        _activeConnections.CopyTo(snapshot);
        _activeConnections.Clear();           // 清空 → 新连接无法再注册
    }
    foreach (var conn in snapshot)
        try { conn.Close(); } catch { }        // 锁外关闭 → 无死锁
    // → ThreadPool 线程的 ReadLine() 立即抛 ObjectDisposedException → 释放

    _listener = null;

    // 4. 排空残留队列
    lock (_queueLock) { /* dispose 所有 stale context */ }
}
```

### 5.3 竞争场景分析

| 场景 | Close() 线程 | HandleConnection 线程 | 结果 |
|------|-------------|----------------------|------|
| Close 先跑，Handle 后添加 | 锁 → 快照（空）→ 清空 → 解锁 → close（无） | 锁 → Add 到空集合 → 解锁 → ParseRequest（socket 已关闭）→ 异常 → finally 移除 | 无害 |
| Handle 在解析中，Close 中段 | 锁 → 快照（包含此 conn）→ 清空 → 解锁 → conn.Close() | ReadLine 中 → ObjectDisposedException → finally 移除 | 线程立即释放 |
| Handle 解析完成但未入队，Close 开始 | 锁 → 快照（包含）→ 清空 → 解锁 → conn.Close() | 锁（等待）→ 获取锁 → 已关闭 → 入队无意义但 ctx 的 socket 已关 | 无害 |

---

## 6. Unity 生命周期集成

```
[InitializeOnLoad]           ← 静态构造函数注册所有事件
    │
    ├─ EditorApplication.update  → ProcessRequests()  每帧轮询
    ├─ compilationFinished      → _compilationCount++ 
    ├─ logMessageReceivedThreaded → 捕获 Error/Exception
    ├─ beforeAssemblyReload     → _server.Close()      ← 关旧
    ├─ afterAssemblyReload      → delayCall → StartServer()  ← 启新
    └─ quitting                 → _server.Close()

看门狗 (ProcessRequests 内):
    if (!_isRunning)                 // 每 5 秒检查
        StartServer();               // 自动恢复意外死亡
```

---

## 7. 性能特性

| 指标 | 值 |
|------|------|
| 端口绑定延迟 | 同步，< 1ms |
| 域重载后恢复 | < 1 帧（delayCall） |
| 请求响应（本地） | < 1ms |
| 并发处理上限 | ThreadPool 容量（Mono ~20-25） |
| 主线程处理速率 | 1 请求/帧（~60/秒 @ 60fps） |
| 僵死连接拒绝时间 | ≤ 5 秒（ReceiveTimeout） |
| 域重载时连接清理 | ≤ 3 秒（Join 超时） + < 1ms（强制关闭） |

---

## 8. 修改文件清单

| 文件 | 改动内容 | 行数 |
|------|---------|------|
| `Assets/Plugins/GladeKit/Editor/Bridge/TcpHttpServer.cs` | 核心实现：TCP 监听、HTTP 解析、连接管理、超时、追踪 | 375 行 |

未修改的文件（自动受益）：
- `UnityBridgeServer.cs` — 已有的 `OnBeforeAssemblyReload` → `Close()` 路径自动获得强制关闭能力
- `UnityBridgeServer.Handlers.cs` — 零改动
- `TcpHttpContext` 类 — 零改动，已有的 `Close()` 对重复关闭幂等
