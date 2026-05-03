# AI Agent Guidelines for CodeShare

This document provides technical context and instructions for AI agents (MCP Clients) interacting with or modifying the CodeShare codebase.

## System Intent

CodeShare is a peer-to-peer collaboration hub for local developer teamwork. It uses **mDNS** for zero-config discovery and **Virtual Aliases** to map local paths to network-accessible share names. All traffic runs over LAN HTTP on port `8000`.

## Architecture

### Projects

| Project | Role |
|---------|------|
| `CodeShare.Core` | Models, interfaces, services (PeerService, SharingService, FileService, DiscoveryService). Shared by all hosts. |
| `CodeShare.Server` | Unified node engine: Kestrel HTTP API, controllers (SharesController, CodeShareController), security middleware. |
| `CodeShare.Wpf` | WPF desktop application with AvalonEdit-based code viewer, MVVM architecture. |
| `CodeShare.Api` | CLI and MCP headless host. Supports `--mode api`, `--mode discovery`, `--mode both`. |
| `CodeShare.Mcp` | MCP tool definitions for AI assistant integration (ListTeammates, SendFile, DownloadFile, etc.). |
| `CodeShare.Tests` | xUnit tests with Moq and ASP.NET Core Test Host. |

### Security Model

- **IP-Based**: Filtering at `SharingService` level per share (`AllowedIps`).
- **User-Based**: WPF and CLI resolve teammate names to IPs for restricted sharing.
- **Token-Based**: Optional Bearer token middleware in `CodeShare.Server`.
- **Path Safety**: `IFileService.NormalizeRelativePath` blocks traversal attacks. Always use it before file operations.

### Persistence

- Share configs: `%USERPROFILE%\Documents\CodeShare\settings\shares.json`
- Audit logs: `%USERPROFILE%\Documents\CodeShare\logs/codeshare.log` (7-day rolling via Serilog)

### API Endpoints

| Endpoint | Method | Purpose |
|----------|--------|---------|
| `/api/shares/discover` | GET | List shares accessible to caller's IP |
| `/api/shares/tree/{alias}` | GET | Recursive file tree for a share |
| `/api/shares/download/{alias}?path=` | GET | Download/view a single file |
| `/api/shares/upload/{alias}` | POST | Upload a file to a share |
| `/api/teammates` | GET | Discover peers on LAN |
| `/api/username` | GET/POST | Get or set developer name |
| `/api/health` | GET | Health check |

## MCP Tool Workflows

### Sending a File

1. Call `ListTeammates` to confirm the target is online.
2. Call `ListTeammateShares(name)` to see available shares.
3. Use `SendFile(localPath, name, alias)` with the absolute path.

### Browsing Remote Code

1. Call `ListTeammateShares(name)` to list shares.
2. The WPF app supports inline viewing via `TryGetFileContentAsync` (fetches content in memory, no disk write, 500KB limit).
3. For agents, use `DownloadFile` to pull specific files.

### Creating a Share

1. Ask the user for access level (Upload, Download, or Both).
2. Call `CreateShare(localPath, alias, targets, allowUpload, allowDownload)`.
3. Defaults are `false` — explicitly set to `true` based on user intent.

## Development

### Commands

- **Build**: `dotnet build`
- **Test**: `dotnet test CodeShare.Tests/CodeShare.Tests.csproj`
- **Run WPF**: `dotnet run --project CodeShare.Wpf/CodeShare.Wpf.csproj`
- **Run CLI**: `dotnet run --project CodeShare.Api/CodeShare.Api.csproj -- --mode both --user <Name>`
- **Publish WPF**: `dotnet publish CodeShare.Wpf/CodeShare.Wpf.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish/standalone/wpf`

### WPF UI Stack

- **Framework**: .NET 10 WPF with MVVM (no framework, manual INotifyPropertyChanged)
- **Code Editor**: AvalonEdit (MIT license, no key required)
- **Theme**: Custom dark theme defined in `App.xaml` (Fluent-inspired)
- **Navigation**: Sidebar with 3 views — Teammates, My Shares, Settings
- **Inline Code Viewer**: Split-panel in Teammates tab (tree + AvalonEdit reader)
- **System Tray**: Hardcodet.NotifyIcon.Wpf

### Constraints

- **Console Output**: In `mcp` or `both` mode, the CLI must not write to `stdout` except for MCP protocol messages.
- **Port**: Node engine binds to port `8000` by default.
- **No Syncfusion**: The project previously used Syncfusion.Edit.WPF but migrated to AvalonEdit. Do not re-introduce Syncfusion dependencies.
