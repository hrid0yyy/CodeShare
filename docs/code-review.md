# CodeShare — Comprehensive Code Review

> **Date:** 2026-04-28  
> **Scope:** Architecture, Security, Code Quality, Performance, Testing  
> **Reviewer:** Copilot

---

## Table of Contents

1. [Security Issues](#-security-issues-high-priority)
2. [Architecture Issues](#-architecture-issues)
3. [Code Quality Issues](#-code-quality-issues)
4. [Performance Issues](#-performance-issues)
5. [Testing Gaps](#-testing-gaps)
6. [Summary Table](#summary-table)

---

## 🔴 Security Issues (High Priority)

### 1. Path Traversal in Download Endpoint
**`CodeShare.Server/Controllers/SharesController.cs`, line 92**

```csharp
var fullPath = _fileService.GetFullPath(share.LocalPath, path);
```

The `path` query parameter is passed directly to `GetFullPath` without first calling `NormalizeRelativePath`. An attacker who can reach the endpoint can supply `?path=../../windows/system.ini` or any path that escapes the share root. `GetFullPath` itself (`FileService.cs:74–77`) only strips a leading slash — it has no traversal protection:

```csharp
public string GetFullPath(string root, string relativePath)
    => Path.Combine(root, relativePath.TrimStart('/', '\\'));
```

By contrast, the upload path in `CodeShareController.cs` (line 99) correctly calls `NormalizeRelativePath` first. The same protection is also absent in `SharesController.Upload` (line 63):

```csharp
var targetDir = _fileService.GetFullPath(share.LocalPath, request.Path ?? "");
```

**Fix:** Call `_fileService.NormalizeRelativePath(path)` and return `BadRequest` on `null` before every call to `GetFullPath`, consistently in both controllers.

---

### 2. Unconditional Localhost Bypass in IP Allowlist
**`CodeShare.Core/Services/SharingService.cs`, lines 132–141**

```csharp
return share.AllowedIps.Contains("*") ||
       share.AllowedIps.Contains(remoteIp) ||
       remoteIp == "127.0.0.1" ||
       remoteIp == "::1" ||
       remoteIp == "localhost";
```

The last three conditions bypass the share's `AllowedIps` list entirely. Any process running on the same host — a compromised dependency, a malicious script, or another application — can upload and download from every share without appearing in the allowlist. This completely undermines user-defined access control.

**Fix:** Remove the hardcoded localhost bypass from `IsIpAllowed`. If localhost access is required, the owner should add `127.0.0.1` to the allowlist explicitly.

---

### 3. Timing Side-Channel in Bearer Token Comparison
**`CodeShare.Server/SecurityMiddleware.cs`, line 29**

```csharp
authHeader.ToString().Substring(7) != _token
```

String equality (`!=`) exits on the first differing character, allowing a timing oracle to recover the token byte-by-byte. Use a constant-time comparison instead:

```csharp
CryptographicOperations.FixedTimeEquals(
    System.Text.Encoding.UTF8.GetBytes(authHeader.ToString().Substring(7)),
    System.Text.Encoding.UTF8.GetBytes(_token));
```

---

### 4. Bearer Token Middleware Placed After `UseAuthorization`
**`CodeShare.Api/Program.cs`, lines 182–184**

```csharp
app.UseAuthorization();
app.UseMiddleware<BearerTokenMiddleware>();
```

ASP.NET Core middleware order is significant. Authentication must precede authorization. Placing `BearerTokenMiddleware` *after* `UseAuthorization` means the framework's built-in authorization layer runs first against an unauthenticated request.

---

### 5. Local File System Paths Leaked to Remote Peers
**`CodeShare.Server/Controllers/SharesController.cs`, line 34**

```csharp
path = s.LocalPath,
```

The `discover` endpoint returns the host's full `LocalPath` (e.g. `C:\Users\alice\Projects\secret-project`) to any peer. This reveals the machine's directory structure. The response should expose only the alias, permissions, and a virtual/relative identifier.

---

### 6. No TLS — All Traffic Is Plaintext
**`CodeShare.Server/StartupOptions.cs`, line 12; `CodeShare.Core/Services/PeerService.cs`, lines 76–78**

The entire protocol (`http://`) transmits file contents, bearer tokens, and path information in the clear. TLS should be enforced even on LAN traffic — self-signed certificates are acceptable in a local-only deployment.

---

### 7. Log Injection via Unvalidated `X-Sender-Name` Header
**`CodeShare.Server/Controllers/CodeShareController.cs`, line 91; `CodeShare.Server/Controllers/SharesController.cs`, line 66**

```csharp
var senderName = Request.Headers["X-Sender-Name"].ToString() ?? "Unknown";
_logger.LogInformation("AUDIT: ... from {Sender} ...", senderName, ...);
```

A remote peer can inject arbitrary content — including newlines and structured text — into `X-Sender-Name`, corrupting structured log output. Sanitize or truncate this value before logging.

---

### 8. Unlimited Upload Size Enables DoS
**`CodeShare.Server/Controllers/CodeShareController.cs`, line 73**

```csharp
[RequestSizeLimit(long.MaxValue)]
```

Removing the request size limit allows an attacker to exhaust disk space or memory. Replace with a sensible, configurable limit (e.g. 500 MB).

---

## 🟠 Architecture Issues

### 9. Duplicate Teammate-to-IP Resolution Logic
**`CodeShare.Mcp/McpTools.cs`, lines 31–43; `CodeShare.Wpf/ViewModels/SharesViewModel.cs`, lines 35–50**

Both `McpTools.CreateShare` and `SharesViewModel.AddShare` contain identical `foreach` loops that resolve username strings to IPs. This logic belongs in `IPeerService` (e.g. `ResolveTargetsAsync(IEnumerable<string>)`).

---

### 10. I/O in Constructors Breaks Testability
**`CodeShare.Core/Services/SharingService.cs`, lines 14–23; `CodeShare.Core/Services/FileService.cs`, lines 11–13**

`SharingService`'s constructor calls `Directory.CreateDirectory`, reads from disk, and mutates state. `FileService`'s constructor also calls `Directory.CreateDirectory`. Constructors should be side-effect-free; initialization I/O should be deferred to an `Initialize()` method or `IHostedService.StartAsync`. This prevents proper unit testing without an actual filesystem.

---

### 11. No Error Handling in `DiscoveryService.StartAdvertising`
**`CodeShare.Core/Infrastructure/DiscoveryService.cs`, lines 28–52**

`StartAdvertising` performs NIC enumeration and starts a UDP multicast listener with no `try/catch`. A failure (e.g. no suitable NIC) propagates as an unhandled exception in the hosted service startup, potentially crashing the application without a useful error message.

---

### 12. `SharingService` Uses `Console.WriteLine` Instead of `ILogger`
**`CodeShare.Core/Services/SharingService.cs`, lines 59–63, 79–81**

```csharp
catch (Exception ex)
{
    Console.WriteLine($"Error loading shares: {ex.Message}");
}
```

Every other service uses `ILogger<T>`. In MCP or WPF mode, where stdout is redirected or suppressed, these errors are silently dropped.

---

### 13. `ShareDiscoveryDto` Declared Inside an Interface File
**`CodeShare.Core/Interfaces/IProjectServices.cs`, lines 36–39**

A DTO is declared inside an interface file. Each public type should have its own file, and DTOs belong in `Models/DTOs/` alongside `ApiModels.cs`.

---

### 14. `RelayCommand` Is Embedded in `TeammatesViewModel.cs`
**`CodeShare.Wpf/ViewModels/TeammatesViewModel.cs`, lines 13–32**

`RelayCommand` is a general-purpose utility class. It should live in its own file (e.g. `Commands/RelayCommand.cs`) to improve discoverability and reuse across ViewModels.

---

### 15. Business Logic in the View
**`CodeShare.Wpf/Views/TeammatesView.xaml.cs`, lines 20–37**

The view holds a direct reference to `IPeerService` and calls `SendFileAsync` in a drag-and-drop event handler. Business logic belongs in the ViewModel. The drag-and-drop handler should delegate to a command on `TeammatesViewModel`.

---

## 🟡 Code Quality Issues

### 16. `IsIpAllowed` Mutates a Parameter
**`CodeShare.Core/Services/SharingService.cs`, line 134**

```csharp
if (remoteIp.StartsWith("::ffff:")) remoteIp = remoteIp.Replace("::ffff:", "");
```

Additionally, `.Replace("::ffff:", "")` replaces *all* occurrences rather than just the prefix. Use `remoteIp[7..]` and assign to a local variable instead of reassigning the parameter.

---

### 17. `DistinctBy(t => t.Name)` Uses a Mutable, User-Controlled Key
**`CodeShare.Core/Services/PeerService.cs`, line 44**

```csharp
return teammates.DistinctBy(t => t.Name).ToList();
```

If two peers share a username (easily crafted since names are user-controlled), one is silently dropped. IP address is a more reliable deduplication key for discovery; names can still be displayed per IP.

---

### 18. Teammate Name Changes Are Never Reflected in the UI
**`CodeShare.Wpf/ViewModels/TeammatesViewModel.cs`, lines 176–188**

```csharp
// No update needed for record types with init-only properties
```

If a peer renames themselves, their old name persists in the UI until they disconnect and reconnect. The refresh logic should replace the existing record rather than skipping the update.

---

### 19. `async void` in WPF App Lifecycle Methods
**`CodeShare.Wpf/App.xaml.cs`, lines 70, 89**

```csharp
protected override async void OnStartup(StartupEventArgs e)
protected override async void OnExit(ExitEventArgs e)
```

`async void` is dangerous because unhandled exceptions are posted to the `SynchronizationContext` and crash the application without recovery. `OnExit` is especially risky — if `_host.StopAsync()` throws, the caller cannot catch it.

---

### 20. Fire-and-Forget Discards Exceptions
**`CodeShare.Wpf/ViewModels/TeammatesViewModel.cs`, lines 57, 78, 99, 102**

```csharp
_ = LoadSharesForSelectedTeammate();
_ = LoadTreeForSelectedShare();
_ = RefreshTeammates();
```

Exceptions from these tasks are silently discarded. Use `AsyncRelayCommand` (CommunityToolkit.Mvvm) or at minimum `.ContinueWith(t => Log.Error(t.Exception, ...))` to surface errors in the UI or logs.

---

### 21. `GetRemoteIp()` Is Duplicated Across Controllers
**`CodeShare.Server/Controllers/CodeShareController.cs`, line 34; `CodeShare.Server/Controllers/SharesController.cs`, line 24**

Both controllers declare identical `private string GetRemoteIp()` helpers. This belongs in a shared base controller class or an `HttpContext` extension method.

---

### 22. `LoadShares` Silently Drops Temporarily Unavailable Shares
**`CodeShare.Core/Services/SharingService.cs`, lines 52–55**

```csharp
if (Directory.Exists(share.LocalPath))
{
    _shares[share.Alias] = share;
}
```

If a shared folder is on a removable drive or network mount that is temporarily offline, the share is silently dropped and permanently removed on the next `SaveShares`. The entry should be loaded regardless and flagged as "unavailable" rather than discarded.

---

### 23. No Sanitization Against Windows Reserved Filenames
**`CodeShare.Core/Services/FileService.cs`, lines 36–37**

```csharp
var fileName = Path.GetFileName(file.FileName);
var fullFilePath = Path.Combine(targetDirectory, fileName);
```

`Path.GetFileName` guards against directory traversal but not against Windows reserved device names (`CON`, `NUL`, `PRN`, `COM1`, `LPT1`, etc.) or empty filenames. An upload with `FileName = "NUL"` would write to the Windows NUL device on Windows hosts.

---

## 🔵 Performance Issues

### 24. No Caching of mDNS Resolution — Full Scan on Every Operation
**`CodeShare.Core/Services/PeerService.cs`, lines 47–50**

```csharp
public async Task<string?> ResolveTeammateIpAsync(string teammateName)
{
    var teammates = await DiscoverTeammatesAsync(); // full mDNS scan
    ...
}
```

Every file transfer triggers a complete `ZeroconfResolver.ResolveAsync` network scan before it starts. A short-lived cache (e.g. 30-second TTL using `IMemoryCache`) would eliminate this latency for typical usage.

---

### 25. `DispatcherTimer` Polls Every 5 Seconds With a Full mDNS Scan
**`CodeShare.Wpf/ViewModels/TeammatesViewModel.cs`, line 96**

```csharp
Interval = TimeSpan.FromSeconds(5)
```

Each tick calls `RefreshTeammates → DiscoverTeammatesAsync → ZeroconfResolver.ResolveAsync`. mDNS resolution waits for a timeout window, so 5-second polls create continuous background load. Use a longer interval (30–60 seconds) or an event-driven mDNS subscription instead.

---

### 26. Synchronous File I/O on a Request Thread
**`CodeShare.Core/Services/SharingService.cs`, lines 66–82**

```csharp
private void SaveShares()
{
    var json = JsonSerializer.Serialize(toSave, ...);
    File.WriteAllText(_settingsPath, json);
}
```

`File.WriteAllText` blocks the calling thread. Since `AddShare` and `RemoveShare` may be called from HTTP request handlers, this blocks a thread-pool thread. Use `File.WriteAllTextAsync` and propagate `async` through the call chain.

---

### 27. `BuildTree` Is Recursive and Unbounded
**`CodeShare.Core/Services/FileService.cs`, lines 45–66**

`BuildTree` recurses into every subdirectory with no depth or file-count limit. Sharing a deeply nested directory (e.g. `node_modules`) risks an enormous HTTP response, high memory pressure, and a potential `StackOverflowException` on extreme nesting. Add configurable limits (e.g. `maxDepth = 10`, `maxFiles = 10 000`) and return a `truncated: true` flag when they are hit.

---

## 🟢 Testing Gaps

### 28. Zero Coverage for Core Business Logic

The test suite covers `FileService` (well) and the two controllers (adequately), but the following are completely untested:

| Component | Risk |
|---|---|
| `SharingService` | Share persistence, IP filtering, localhost bypass, save/load |
| `PeerService` | Network operations, error handling, mDNS parsing |
| `BearerTokenMiddleware` | Token comparison, missing header, `null` config |
| `DiscoveryService` | mDNS startup, name-change handling, NIC filtering |
| `McpTools` | All 9 tool functions |
| Path traversal end-to-end | The most critical security scenario |

The `SharesController.DownloadFile` path traversal bug (item 1) is not caught by any existing test because no test passes a `../../`-style path to the download endpoint.

---

## Summary Table

| # | Severity | Area | File | Line(s) |
|---|---|---|---|---|
| 1 | 🔴 Critical | Path Traversal (Download) | `SharesController.cs` | 92 |
| 2 | 🔴 Critical | Path Traversal (Upload) | `SharesController.cs` | 63 |
| 3 | 🔴 High | Localhost IP Bypass | `SharingService.cs` | 138–140 |
| 4 | 🔴 High | Timing Attack on Bearer Token | `SecurityMiddleware.cs` | 29 |
| 5 | 🔴 High | Middleware Order | `Program.cs` | 182–184 |
| 6 | 🟠 High | Local Path Leaked to Peers | `SharesController.cs` | 34 |
| 7 | 🟠 High | No TLS | `PeerService.cs` | 76–78 |
| 8 | 🟠 Medium | Log Injection | `CodeShareController.cs` | 91 |
| 9 | 🟠 Medium | Unlimited Upload Size | `CodeShareController.cs` | 73 |
| 10 | 🟠 Medium | Duplicate Resolution Logic | `McpTools.cs` / `SharesViewModel.cs` | 31–43 / 35–50 |
| 11 | 🟠 Medium | I/O in Constructors | `SharingService.cs` / `FileService.cs` | 14–23 / 11–13 |
| 12 | 🟠 Medium | No Error Handling in mDNS Start | `DiscoveryService.cs` | 28–52 |
| 13 | 🟡 Low | No Logger in SharingService | `SharingService.cs` | 62, 80 |
| 14 | 🟡 Low | DTO in Interface File | `IProjectServices.cs` | 36–39 |
| 15 | 🟡 Low | Business Logic in View | `TeammatesView.xaml.cs` | 20–37 |
| 16 | 🟡 Low | Parameter Mutation | `SharingService.cs` | 134 |
| 17 | 🟡 Low | Dedup by Mutable Name | `PeerService.cs` | 44 |
| 18 | 🟡 Low | Stale Names in UI | `TeammatesViewModel.cs` | 186–188 |
| 19 | 🟡 Low | `async void` Lifecycle Methods | `App.xaml.cs` | 70, 89 |
| 20 | 🟡 Low | Fire-and-Forget Exceptions | `TeammatesViewModel.cs` | 57, 78, 99, 102 |
| 21 | 🟡 Low | Duplicated `GetRemoteIp` | Both controllers | 34 / 24 |
| 22 | 🟡 Low | Silent Share Drop on Unmount | `SharingService.cs` | 52–55 |
| 23 | 🟡 Low | Reserved Filename Risk | `FileService.cs` | 36–37 |
| 24 | 🔵 Perf | No mDNS Resolution Cache | `PeerService.cs` | 47–50 |
| 25 | 🔵 Perf | Aggressive 5-Second Polling | `TeammatesViewModel.cs` | 96 |
| 26 | 🔵 Perf | Sync File I/O on Request Thread | `SharingService.cs` | 66–82 |
| 27 | 🔵 Perf | Unbounded `BuildTree` Recursion | `FileService.cs` | 45–66 |
| 28 | 🟢 Test | Missing Coverage for Core Logic | `SharingService`, `PeerService`, middleware, MCP | — |
