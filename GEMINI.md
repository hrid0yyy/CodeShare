# Gemini/AI Agent Guidelines for CodeShare

This document provides technical context and instructions for AI agents (MCP Clients) interacting with or modifying the CodeShare codebase.

## 🧠 System Intent
CodeShare is a peer-to-peer collaboration hub. Its primary goal is to bypass cloud storage for local developer teamwork. It uses **mDNS** for "Zero Config" discovery and **Virtual Aliases** to map local paths to network-accessible names.

## 🏗️ Architectural Map
- **CodeShare.Hosting**: Contains the single source of truth for service registrations. Use `AddCodeShareCore` and `AddCodeShareDiscovery` to initialize any new host (WPF, CLI, etc.).
- **Security Model**: 
    - **IP-Based**: Filtering happens at the `SharingService` level.
    - **Token-Based**: Optional Bearer token middleware for HTTP endpoints.
    - **Permission Flags**: `AllowUpload` and `AllowDownload` must be explicitly checked in controllers.
- **Persistence**: Shared folders and permissions are stored in `%USERPROFILE%\Documents\CodeShare\settings\shares.json`.

## 🛠️ MCP Tool Workflows for Agents

### 1. Sending a File
When asked to "Send a file to X":
1. Call `ListTeammates` to confirm X is online.
2. Call `ListTeammateShares(X)` to see where they want files.
3. Use `SendFile` with the absolute path of your local file and the teammate's alias.

### 2. Discovering and Downloading Work
When asked to "Check what X is working on" or "Get a file from X":
1. Call `ListTeammateShares(X)`.
2. Call `ListTeammateFiles(X, alias)` to browse their directory tree remotely.
3. Call `DownloadFile(X, alias, remoteFilePath, localDir)` to pull the file to your machine.

### 3. Creating a Share
When asked to "Share my project with X":
1. Resolve X's IP using `ListTeammates`.
2. Ask the user for the type of access (Upload, Download, or Both).
3. Call `CreateShare(localPath, alias, "X_username", allowUpload, allowDownload)`.
   - **Important**: Defaults are `false`. You must explicitly set them to `true` based on user intent.

## ⚠️ Critical Constraints
- **Console Output**: In `mcp` or `both` mode, the application **must not** write to `stdout` except for MCP protocol messages. All application logging is redirected to the file system via Serilog.
- **Path Normalization**: Always use `IFileService.NormalizeRelativePath` before performing file operations to prevent path traversal vulnerabilities.
- **Standard Protocol**: The server binds to `127.0.0.1:8000` by default.

## 🧪 Development Workflow
- **Building**: Use `dotnet build`.
- **Publishing**: Use `dotnet publish -c Release -r win-x64 --self-contained true -o ./publish /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true`.
- **Adding Features**: Add service interfaces to `CodeShare.Core`, implementations to `CodeShare.Core.Services`, and register them in `CodeShare.Hosting`.
