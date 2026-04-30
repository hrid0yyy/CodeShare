# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Development Commands

### Running Applications
- **WPF Desktop App**: `dotnet run --project CodeShare.Wpf/CodeShare.Wpf.csproj`
- **CLI/MCP Server**: `dotnet run --project CodeShare.Api/CodeShare.Api.csproj -- --mode both --user <YourName>`
- **Backend API Only**: `dotnet run --project CodeShare.Api/CodeShare.Api.csproj -- --mode api --user <YourName>`
- **Discovery Service Only**: `dotnet run --project CodeShare.Api/CodeShare.Api.csproj -- --mode discovery --user <YourName>`

### Testing
- **Run All Tests**: `dotnet test CodeShare.Tests/CodeShare.Tests.csproj`
- **Run Specific Test**: `dotnet test --filter "FullyQualifiedName~<Namespace.Class.Method>"`
- **Run Tests with Coverage**: `dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=lcov`
- **Watch Mode**: `dotnet watch test --project CodeShare.Tests/CodeShare.Tests.csproj`

### Project Structure
The solution follows a modular architecture:
- **CodeShare.Core**: Core business logic, interfaces, and P2P infrastructure shared across all projects
- **CodeShare.Server**: Unified node engine owning HTTP API (Kestrel), configuration, and security middleware
- **CodeShare.Wpf**: Human-facing desktop application with modern Fluent-inspired UI
- **CodeShare.Api**: Agent-facing CLI and MCP host for AI assistant integration
- **CodeShare.Mcp**: Tool definitions enabling AI assistants to autonomously collaborate via MCP protocol
- **CodeShare.Tests**: Unit tests using xUnit, Moq, and ASP.NET Core Test Host

### Key Features
- **Peer-to-Peer Discovery**: Automatic mDNS-based peer discovery using Zeroconf/Bonjour
- **MCP Native**: Exposes tools for AI assistants to browse shares, upload/download files, and manage permissions
- **Granular Security**: Share-level access control via Allowed Users/IPs restrictions
- **Zero Configuration**: Automatic local network discovery without manual setup
- **Audit Logging**: All file transfers logged to `%USERPROFILE%/Documents/CodeShare/logs/codeshare.log`
- **Persistence**: Share configurations saved to `%USERPROFILE%/Documents/CodeShare/settings/shares.json`

### MCP Server Configuration
For AI assistant integration, configure the MCP server in your AI extension settings:
```json
{
  "mcpServers": {
    "codeshare": {
      "command": "dotnet",
      "args": [
        "run",
        "--project", "CodeShare.Api/CodeShare.Api.csproj",
        "--",
        "--mode", "both",
        "--user", "YourName"
      ]
    }
  }
}
```