# CodeShare Project Documentation

## Overview
CodeShare is a .NET 8 Web API and **MCP (Model Context Protocol) Server** designed for local network file sharing and discovery. It enables users and AI assistants to discover sharing nodes on a local network via mDNS and provides tools for automated file management.

## Key Features
- **Service Discovery**: Uses `Makaretu.Dns.Multicast` to advertise and `Zeroconf` to discover teammates.
- **Dynamic Routing**: Automatically finds teammate IP addresses via their username.
- **Dual Mode Operation**:
    - **Web API**: Standard HTTP interface for file uploads, browsing, and peer discovery.
    - **MCP Server**: Provides AI-callable tools for local file operations and peer-to-peer sharing.
- **File Management**: 
    - **Send File**: Automatically discover a teammate and upload a file to their dropzone.
    - **List Files**: View files in the local sharing root (`Documents\CodeShare`).
    - **List Teammates**: See who else is online and ready to receive files.

## Project Structure
- `Program.cs`: Entry point with dual-mode logic and username argument parsing.
- `McpTools.cs`: Implementation of MCP tools (`SendFile`, `ListLocalFiles`, `CheckLocalExists`, `ListTeammates`).
- `DiscoveryService.cs`: Background service for mDNS advertising.
- `Controllers/CodeShareController.cs`: Web API endpoints, including the new `/api/teammates` peer discovery.

## How to use the Binary
1. Go to the `publish` folder and find `CodeShare.exe`.
2. To run normally with your name: `CodeShare.exe YourName`
3. To run as an MCP server for your AI: `CodeShare.exe mcp YourName`

## MCP Server Configuration
To use this in an AI extension (e.g., Cline/Roo Code), use this config:

```json
{
  "mcpServers": {
    "codeshare": {
      "command": "E:/CodeShare/CodeShare/publish/CodeShare.exe",
      "args": ["mcp", "YourName"]
    }
  }
}
```

### Available MCP Tools
| Tool | Description |
|------|-------------|
| `ListTeammates` | Shows all available people on your local network. |
| `SendFile` | Finds a teammate by name and sends them a local file. |
| `ListLocalFiles` | Lists files in your local `Documents\CodeShare` folder. |
| `CheckLocalExists` | Checks if a specific file/folder exists locally. |
