# Gemini/AI Agent Guidelines for CodeShare

This document provides technical context and instructions for AI agents (MCP Clients) interacting with or modifying the CodeShare codebase.

## 🧠 System Intent
CodeShare is a peer-to-peer collaboration hub. Its primary goal is to bypass cloud storage for local developer teamwork. It uses **mDNS** for "Zero Config" discovery and **Virtual Aliases** to map local paths to network-accessible names.

## 🏗️ Architectural Map
- **CodeShare.Server**: The unified node engine. Contains the single source of truth for service registrations and the HTTP API (Kestrel). Use `AddCodeShareCore`, `AddCodeShareDiscovery`, and `AddCodeShareControllers` to initialize any host.
- **Security Model**: 
    - **IP-Based**: Filtering happens at the `SharingService` level.
    - **User-Based**: The WPF and CLI can resolve teammate names to IPs for restricted sharing.
    - **Token-Based**: Optional Bearer token middleware in `CodeShare.Server`.
- **Persistence**: Shared folders and permissions are stored in `%USERPROFILE%\Documents\CodeShare\settings\shares.json`.

## 🛠️ MCP Tool Workflows for Agents

### 1. Sending a File
When asked to "Send a file to X":
1. Call `ListTeammates` to confirm X is online.
2. Call `ListTeammateShares(X)` to see where they want files.
3. Use `SendFile` with the absolute path of your local file and the teammate's alias.

### 2. Discovering Work
When asked to "Check what X is working on":
1. Call `ListTeammateShares(X)`.
2. Use `DownloadFile(X, alias, remoteFilePath, localDir)` to pull specific files.
*(Note: Recursive tree browsing has been removed for security; agents must request specific files or have them shared directly.)*

### 3. Creating a Share
When asked to "Share my project with X":
1. Ask the user for the type of access (Upload, Download, or Both).
2. Call `CreateShare(localPath, alias, "X_username", allowUpload, allowDownload)`.
   - **Important**: Defaults are `false`. You must explicitly set them to `true` based on user intent.

## ⚠️ Critical Constraints
- **Console Output**: In `mcp` or `both` mode, the CLI **must not** write to `stdout` except for MCP protocol messages. All application logging is redirected to the file system via Serilog.
- **Path Normalization**: Always use `IFileService.NormalizeRelativePath` before performing file operations.
- **Standard Protocol**: The node engine binds to port `8000` by default.

## 🧪 Development Workflow
- **Building**: Use `dotnet build`.
- **Project Structure**:
    - `CodeShare.Core`: Reusable business logic.
    - `CodeShare.Server`: Unified engine & API (Shared by WPF and CLI).
    - `CodeShare.Wpf`: Desktop UI.
    - `CodeShare.Api`: CLI/MCP headless host.
