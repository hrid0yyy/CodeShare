# CodeShare

CodeShare is a high-performance .NET peer-to-peer collaboration hub designed for seamless local network file sharing and discovery. It allows developers, AI assistants, and teams to collaborate by discovering peers, sharing specific folders, and transmitting files directly between machines without a cloud intermediary.

## 🚀 Key Features

- **Modern WPF Interface**: A beautiful Fluent-inspired desktop app for easy file management and peer discovery.
- **Unified Node Engine**: Every instance (WPF or CLI) acts as a full peer capable of sending, receiving, and sharing.
- **Automated Discovery**: Real-time mDNS advertising and scanning using Zeroconf.
- **MCP Native**: Provides a rich set of tools for AI assistants (like Claude or Gemini) to autonomously collaborate.
- **Granular Security**: Restricted sharing with **Allowed Users/IPs** support—resolve teammates by username.
- **Zero Configuration**: No complex setup; discovery is handled automatically on your local LAN.

## 🛠️ Architecture

The project follows a modular, engine-based architecture:
- **`CodeShare.Core`**: Business logic, interfaces, and P2P infrastructure.
- **`CodeShare.Server`**: The unified node engine. Owns the HTTP API, Kestrel configuration, and security middleware.
- **`CodeShare.Wpf`**: The human-facing desktop application.
- **`CodeShare.Api`**: The agent-facing CLI and MCP host.
- **`CodeShare.Mcp`**: Tool definitions for AI integration.

## 📦 Getting Started

### 🖥️ Desktop Application (Recommended for Humans)
The WPF app provides the full CodeShare experience with a modern UI.
```powershell
dotnet run --project CodeShare.Wpf/CodeShare.Wpf.csproj
```

### 🤖 CLI / MCP Server (Recommended for AI Agents)
The headless CLI is perfect for terminal use or background integration with AI tools.
```powershell
dotnet run --project CodeShare.Api/CodeShare.Api.csproj -- --mode both --user YourName
```

### MCP Configuration
Add this to your AI extension settings (e.g., `cline_mcp_settings.json`):

```json
{
  "mcpServers": {
    "codeshare": {
      "command": "dotnet",
      "args": [
        "run",
        "--project", "C:/Path/To/CodeShare.Api/CodeShare.Api.csproj",
        "--",
        "--mode", "both",
        "--user", "YourName"
      ]
    }
  }
}
```

## 🔐 Security & Persistence
- **Audit Logs**: All transfers are recorded at `%USERPROFILE%/Documents/CodeShare/logs/codeshare.log`.
- **Persistence**: Shared folders and permissions are saved at `%USERPROFILE%/Documents/CodeShare/settings/shares.json`.
- **Access Control**: Every share can be restricted to specific teammates or IP addresses.
