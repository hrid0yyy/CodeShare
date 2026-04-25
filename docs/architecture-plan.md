# CodeShareMCP – Architecture Plan & Recommendations

_Last updated: 2026-04-25_

---

## 1. Goals

This document captures a forward-looking plan for evolving **CodeShareMCP** so it can
support multiple "front-ends" (MCP tools, Web API, and future UIs such as WPF or a
website) while keeping core functionality reusable, testable, and secure.

Primary goals:

- Keep **core capabilities** (sharing rules, file operations, discovery, peer
  communication) in reusable libraries that are host-agnostic.
- Support multiple adapters:
  - **MCP server** – LLM/AI-assistant integration over stdio
  - **Web API** – HTTP/Swagger surface for manual use, scripts, and future web UIs
  - **Desktop UI** (WPF/WinUI/MAUI) – either in-process or connected over localhost
- Remove the coupling where the MCP host must start the Web API host just to obtain a
  DI container.
- Improve security posture for any HTTP binding that is exposed on the LAN.

Non-goals (for now):

- Premature performance optimisation (service mesh, gRPC, distributed tracing).
- Breaking the existing single-executable entry-point model unnecessarily.

---

## 2. Current State

### 2.1 Repository layout

| Project | Role |
|---|---|
| `CodeShare.Api` | ASP.NET Core Web API host (entry point, controllers, Swagger) |
| `CodeShare.Core` | Domain interfaces, services, models, and infrastructure |
| `CodeShare.Mcp` | MCP tool implementations |
| `CodeShare.Tests` | Unit and integration tests |

### 2.2 Entry point (`CodeShare.Api/Program.cs`)

`Main(string[] args)`:

1. Parses `args` for the string `"mcp"` and an optional username.
2. **Web-only mode** (no `mcp` arg): creates and runs `WebApplication`.
3. **Combined mode** (`mcp` arg present):
   - Creates `WebApplication` with `silenceConsole: true` and calls `webApp.RunAsync()`.
   - Creates a separate `IHost` (the MCP host) and resolves services directly from
     `webApp.Services`, sharing the exact same singleton instances.
   - Awaits `RunMcpServer(args, webApp.Services)`.

### 2.3 Current coupling

Because `RunMcpServer` receives `IServiceProvider` from `webApp`, the MCP host is
tightly coupled to the Web API host:

- `DiscoveryService` is only registered inside `CreateWebApplication`, so MCP-only
  cannot run discovery without also starting the web host.
- Adding a new capability (e.g. a WPF app) would also need to "go through" the web host
  to get services, which is not a natural pattern for a desktop process.

---

## 3. Recommended Target Architecture

### 3.1 Overview: "Core + Hosting + Adapters"

```
┌──────────────────────────────────────────────────┐
│               CodeShare.Hosting                  │
│  (shared DI registrations, options, config)      │
└──────────────┬───────────────────────────────────┘
               │ referenced by
   ┌───────────┼────────────────────────┐
   ▼           ▼                        ▼
CodeShare.Api  CodeShare.Mcp  (future) CodeShare.Wpf
(controllers,  (MCP tools,             (MVVM, views,
 Swagger,       stdio transport)        local UI)
 HTTP pipeline)
```

All three hosts call the same shared registration methods. No host needs another host's
container.

### 3.2 Proposed new project: `CodeShare.Hosting`

Create a new class-library project `CodeShare.Hosting` that exposes extension methods
on `IServiceCollection`:

```csharp
// Registers ISettingsService, ISharingService, IFileService, IPeerService
public static IServiceCollection AddCodeShareCore(
    this IServiceCollection services,
    IConfiguration config) { … }

// Registers DiscoveryService as IHostedService
public static IServiceCollection AddCodeShareDiscovery(
    this IServiceCollection services) { … }
```

Both `CodeShare.Api` and `CodeShare.Mcp` (and any future client) reference
`CodeShare.Hosting` and call the same methods during host construction.

### 3.3 Revised `Program.cs` sketch

```csharp
if (isMcp)
{
    // MCP host – fully self-contained
    var builder = Host.CreateApplicationBuilder(args);
    builder.Services.AddCodeShareCore(builder.Configuration);
    builder.Services.AddCodeShareDiscovery();
    builder.Services
        .AddMcpServer()
        .WithStdioServerTransport()
        .WithToolsFromAssembly(typeof(McpTools).Assembly);
    await builder.Build().RunAsync();
    return;
}

// Web host – fully self-contained
var webBuilder = WebApplication.CreateBuilder(args);
webBuilder.Services.AddCodeShareCore(webBuilder.Configuration);
webBuilder.Services.AddCodeShareDiscovery();
webBuilder.Services.AddControllers();
webBuilder.Services.AddEndpointsApiExplorer();
webBuilder.Services.AddSwaggerGen();
var app = webBuilder.Build();
// … middleware …
await app.RunAsync();
```

No service instances are shared between hosts at runtime; each host builds its own
independent DI container from the same registration methods.

---

## 4. Run Modes

| Mode | How to start | What runs |
|---|---|---|
| **Web-only** | `codeshare [username]` | Web API + DiscoveryService |
| **MCP-only** | `codeshare mcp [username]` | MCP server + DiscoveryService |
| **Combined** | `codeshare both [username]` _(future)_ | Web API + MCP server + DiscoveryService |

### 4.1 Combined mode (future)

If a combined mode is needed (useful for development), it can be implemented using
.NET's `IHostedService`-based composition in a single generic host rather than starting
two fully separate hosts:

```
GenericHost
  ├── WebApplication (as a hosted service via UseWebHost)
  └── MCP transport (as a hosted service)
```

Both share the same DI container from a single call to `AddCodeShareCore(...)`.

---

## 5. Security Recommendations

### 5.1 HTTP binding

The current default binds to `http://0.0.0.0:8000`, exposing the API on all network
interfaces including LAN.

Recommendations:

1. **Default to localhost** – bind to `http://127.0.0.1:8000` unless LAN access is
   explicitly configured.
2. **Opt-in LAN binding** – expose a configuration key, e.g.
   `"Hosting:BindAddress": "0.0.0.0"`, that the user must set intentionally.
3. **Document the risk** – add a warning to the README when LAN binding is active.

### 5.2 Authentication

Even on a trusted LAN, consider adding a lightweight auth mechanism:

- **Shared API key / bearer token** – generated at first run and stored locally;
  callers must include `Authorization: Bearer <token>`.
- **Per-peer trust model** – extend `IPeerService` to maintain an allow-list of
  approved peer IDs (already partially in scope given `PeerService` exists).

### 5.3 Share-level permission enforcement

Ensure every download/upload endpoint verifies:

- The share alias is valid and currently active.
- The operation (upload/download) is permitted for that share.
- The caller is in the peer allow-list (if auth is enabled).

### 5.4 Audit logging

Extend Serilog logging (already in use) to record:

- Share creation and removal events.
- Each upload/download attempt (success and failure).
- Rejected auth/permission checks with the requester's IP.

---

## 6. UI Considerations

### 6.1 WPF (desktop) – two options

**Option A – In-process backend**

WPF app hosts `CodeShare.Hosting` registrations directly inside the desktop process.
No HTTP port is needed for UI↔backend communication; the UI calls services directly.

```
WPF Process
  └── IHost (AddCodeShareCore + AddCodeShareDiscovery)
        └── WPF window → calls IFileService, ISharingService directly
```

_Pros:_ no open port; simplest for a local-only tool.  
_Cons:_ harder for other devices to reach the same instance; no REST surface.

**Option B – WPF as a client**

Backend runs as a separate process (Web API or generic host). WPF talks to it over
`http://localhost:8000`.

```
Backend Process (Web API)          WPF Process
  └── IHost                   →       └── HttpClient → localhost:8000
        └── AddCodeShareCore
```

_Pros:_ clear separation; same API can serve a web UI later.  
_Cons:_ two processes; slightly more complex deployment.

### 6.2 Website (web UI)

A browser-based UI always needs an HTTP backend. Keeping `CodeShare.Api` and its REST
controllers is the right choice here. The suggested changes in §3 do not remove any
controllers; they only relocate the DI registrations.

---

## 7. Concrete Incremental Implementation Phases

### Phase 1 – Extract shared DI registrations _(highest priority)_

1. Add project `CodeShare.Hosting` (class library, targets `net9.0` to match existing
   projects).
2. Move `AddCodeShareCore(...)` and `AddCodeShareDiscovery()` extension methods into
   `CodeShare.Hosting`.
3. Update `CodeShare.Api/Program.cs` → `CreateWebApplication` to call
   `services.AddCodeShareCore(config)` and `services.AddCodeShareDiscovery()`.
4. Update `RunMcpServer` to build its **own** host using the same methods instead of
   receiving `webApp.Services`.
5. Remove the direct `webApp.RunAsync()` call from MCP startup path.

**Acceptance criteria:** `dotnet run` (web) and `dotnet run -- mcp` (MCP) both start
cleanly; existing tests pass.

### Phase 2 – Clarify modes and configuration

1. Define a `StartupOptions` record / class that is parsed from `args` and
   `appsettings.json`.
2. Replace the raw `args.Contains("mcp")` check with a clean options object.
3. Add a `"Hosting:BindAddress"` configuration key and update `UseUrls(...)`.

### Phase 3 – Security hardening

1. Change default bind address to `127.0.0.1`.
2. Add optional bearer-token middleware (enabled via config).
3. Add share-level permission checks to all file-transfer endpoints.
4. Extend Serilog with audit events.

### Phase 4 – Prepare for UI clients

1. Review and stabilise DTO contracts (add `[JsonPropertyName]` attributes if needed).
2. Optionally generate an OpenAPI client for WPF / other consumers using
   `dotnet-openapi` or NSwag.
3. Decide on Option A vs Option B for WPF (§6.1) and scaffold the project.

---

## 8. Testing Recommendations

### 8.1 Unit tests (`CodeShare.Tests`)

Continue testing core services in isolation using mocks/fakes for:

- `ISharingService` – share creation, listing, removal.
- `IFileService` – path resolution, permission checks.
- `IPeerService` – peer registration, discovery.

### 8.2 Integration tests

Add integration tests that exercise full host startup:

- Start the Web API host with `WebApplicationFactory<Program>` and assert that
  `DiscoveryService` is registered and the `/shares` endpoint responds.
- Start the MCP host (after Phase 1) with a test transport and assert that tool calls
  return expected results.

### 8.3 Avoiding flaky network tests

`DiscoveryService` likely involves UDP broadcast. Abstract the transport behind an
interface (`IDiscoveryTransport`) so tests can inject a fake/in-memory transport and
avoid real network I/O.

---

## 9. Summary

| Topic | Recommendation |
|---|---|
| **Architecture pattern** | Core + Hosting (shared DI) + Adapters (API, MCP, future UI) |
| **New project** | `CodeShare.Hosting` – single source of truth for DI registrations |
| **Run modes** | Web-only (default), MCP-only, Combined (future) |
| **HTTP default binding** | `127.0.0.1`; opt-in LAN binding via config |
| **Auth** | Shared bearer token at minimum; per-peer trust for LAN |
| **WPF (if built)** | In-process for local-only; API-client for multi-device |
| **Website (if built)** | Keep Web API; UI calls `http://localhost:8000` |
| **Immediate priority** | Phase 1 – extract `CodeShare.Hosting` to decouple hosts |
| **Testing** | Unit tests for services; integration tests for host startup + endpoints |

The current codebase is already well-positioned for this evolution: `CodeShare.Core`
holds the domain logic, and the API/MCP split is already present. The main work is
lifting shared registrations out of `CreateWebApplication` so every future host
(including WPF) can use them without depending on the Web API.
