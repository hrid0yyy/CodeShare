# CodeShare

CodeShare is a high-performance .NET 8 Web API and **MCP (Model Context Protocol) Server** designed for seamless local network file sharing and discovery. It allows developers and AI assistants to collaborate by discovering peers, sharing specific folders, and transmitting files directly between machines without a cloud intermediary.

## 🚀 Key Features

- **Automated Discovery**: Real-time mDNS advertising and scanning using Zeroconf.
- **MCP Native**: Provides a rich set of tools for AI assistants (like Cline or Roo Code) to manage files and teammates.
- **Secure Sharing**: Virtual aliases allow you to share specific local folders with granular permissions (Upload/Download). Access defaults to **private (false)** for maximum security.
- **Persistence**: Your shared folder configurations and permissions are saved and reloaded automatically.
- **Zero Configuration**: Discovery and routing are handled automatically via usernames.

## 🛠️ Architecture

The project follows clean architecture principles:
- **Interfaces**: Decoupled service definitions for testability.
- **Services**: Business logic for file operations, peer communication, and sharing rules.
- **Infrastructure**: Low-level network discovery implementation.
- **Controllers**: RESTful endpoints for manual or browser-based interactions.
- **MCP Layer**: Dedicated tool definitions for LLM integration.

## 📦 Getting Started

### Installation
1. Download the [standalone executable](publish/standalone/CodeShare.exe).
2. No .NET runtime installation is required for the standalone version.

### Usage
- **Normal Mode**: `CodeShare.exe YourName`
- **MCP Mode**: `CodeShare.exe mcp YourName` (required for AI integration)

### MCP Configuration
Add this to your AI extension settings (e.g., `cline_mcp_settings.json`):

```json
{
  "mcpServers": {
    "codeshare": {
      "command": "C:/Path/To/CodeShare.exe",
      "args": ["mcp", "YourName"]
    }
  }
}
```

## 🛠️ MCP Tools

| Tool | Description |
|------|-------------|
| `ListTeammates` | See who is online on your local network. |
| `ListTeammateShares` | Discover what folders a teammate has shared with you. |
| `ListTeammateFiles` | Browse the contents of a teammate's shared folder. |
| `DownloadFile` | Download a file from a teammate's shared folder. |
| `SendFile` | Send a local file to a teammate's dropzone or specific share. |
| `CreateShare` | Share a local folder with an alias and access controls. |
| `ListShares` | View your own active shares. |

## 📂 Project Structure
```text
├── Controllers/    # Web API Endpoints
├── Interfaces/     # Service abstractions
├── Services/       # Business Logic (File, Peer, Sharing)
├── Infrastructure/ # mDNS Discovery
├── Models/         # Data DTOs and Entities
└── Mcp/            # MCP Tool Implementations
```
