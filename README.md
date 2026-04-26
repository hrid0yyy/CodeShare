# CodeShare

CodeShare is a high-performance .NET 8 Web API and **MCP (Model Context Protocol) Server** designed for seamless local network file sharing and discovery. It allows developers and AI assistants to collaborate by discovering peers, sharing specific folders, and transmitting files directly between machines without a cloud intermediary.

## 🚀 Key Features

- **Automated Discovery**: Real-time mDNS advertising and scanning using Zeroconf.
- **MCP Native**: Provides a rich set of tools for AI assistants (like Claude or Gemini) to manage files and teammates.
- **Secure Sharing**: Virtual aliases allow you to share local folders with granular permissions. Access defaults to **private** for maximum security.
- **Audit Logging**: All file interactions (uploads, downloads, browses) are recorded in an audit log.
- **Multi-Mode Support**: Run as a Web API, an MCP Server, or both simultaneously.
- **Zero Configuration**: Discovery and routing are handled automatically via usernames on your local LAN.

## 🛠️ Architecture

The project is structured into modular components for maximum flexibility:
- **`CodeShare.Core`**: Domain logic, interfaces, and infrastructure (mDNS).
- **`CodeShare.Hosting`**: Centralized service registration and shared hosting logic.
- **`CodeShare.Api`**: RESTful controllers and HTTP pipeline (Web Mode).
- **`CodeShare.Mcp`**: Tool implementations for AI integration (MCP Mode).

Detailed Documentation:
- [API Endpoints Reference](docs/api-endpoints.md)
- [MCP Tools Reference](docs/mcp-tools.md)
- [Architecture Plan](docs/architecture-plan.md)

## 📦 Getting Started

### Installation
1. Download the [standalone executable](publish/standalone/CodeShare.exe).
2. No .NET runtime installation is required for the standalone version.

### Usage
Run the application using the following modes:
- **Web Only**: `CodeShare.exe YourName` (Teammates can send you files).
- **MCP Only**: `CodeShare.exe --mode mcp YourName` (AI integration only).
- **Combined**: `CodeShare.exe --mode both YourName` (Recommended for full collaboration).

### Command Line Flags
| Flag | Description | Default |
|------|-------------|---------|
| `--mode` | `web`, `mcp`, or `both` | `web` |
| `--user` | Your broadcasted developer name | N/A |
| `--bind` | IP address to bind to | `127.0.0.1` |
| `--port` | Port to listen on | `8000` |

### MCP Configuration
Add this to your AI extension settings (e.g., `cline_mcp_settings.json`):

```json
{
  "mcpServers": {
    "codeshare": {
      "command": "C:/Path/To/CodeShare.exe",
      "args": ["--mode", "both", "--user", "YourName"]
    }
  }
}
```

## 🔐 Security & Persistence
- **Logs**: Located at `%USERPROFILE%/Documents/CodeShare/logs/codeshare.log`.
- **Settings**: Your shares are saved at `%USERPROFILE%/Documents/CodeShare/settings/shares.json`.
- **Default Share**: The `default` share points to `%USERPROFILE%/Documents/CodeShare` and is active by default with upload/download permissions for your local network.
