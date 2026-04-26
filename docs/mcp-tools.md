# CodeShare MCP Tools Documentation

This document describes the tools available to AI assistants (like Claude, Gemini, or Roo Code) via the CodeShare **Model Context Protocol (MCP)** server. These tools allow the AI to autonomously manage files, discover teammates, and collaborate across the local network.

---

## 🛠️ Tool Reference

### `ListTeammates`
Lists all CodeShare peers currently available on the local network.
- **Arguments**: None.
- **Returns**: A list of usernames and their corresponding IP addresses.

### `ListTeammateShares`
Discovers which folders a specific teammate has shared with you.
- **Arguments**:
    - `teammateName` (string): The name of the teammate (e.g., "sarah").
- **Returns**: A list of virtual aliases (e.g., "frontend", "docs") available on that machine.

### `ListTeammateFiles`
Browses the contents of a teammate's shared folder.
- **Arguments**:
    - `teammateName` (string): The name of the teammate.
    - `shareAlias` (string): The virtual name of the share.
    - `remoteSubPath` (string, optional): Sub-directory to browse.
- **Returns**: A list of files and directories.

### `DownloadFile`
Downloads a file from a teammate's machine to your local system.
- **Arguments**:
    - `teammateName` (string)
    - `shareAlias` (string)
    - `remoteFilePath` (string): Relative path to the file on their machine.
    - `localDestinationDirectory` (string): Where to save it locally.
- **Returns**: Success message or error details.

### `SendFile`
Sends a local file to a teammate.
- **Arguments**:
    - `localFilePath` (string): Absolute path to the file on your machine.
    - `teammateName` (string)
    - `shareAlias` (string, default: "default")
    - `remoteSubPath` (string, optional)
- **Returns**: Confirmation of the transmission.

---

## 📂 Local Management Tools

### `CreateShare`
Shares a local folder with teammates.
- **Arguments**:
    - `localPath` (string): Absolute path to the folder.
    - `alias` (string): Virtual name for the share.
    - `allowedTargets` (string): Comma-separated usernames or IPs (use `*` for everyone).
    - `allowUpload` (bool, default: false)
    - `allowDownload` (bool, default: false)

### `ListShares`
Lists all folders you are currently sharing with others.

### `RemoveShare`
Stops sharing a folder.
- **Arguments**:
    - `alias` (string): The alias of the share to remove.

### `CheckLocalExists` / `ListLocalFiles`
Utility tools for the AI to verify and browse your own `default` CodeShare dropzone.

---

## 👤 Identity Tools

### `GetUsername`
Returns your current broadcasted name.

### `SetUsername`
Updates your broadcasted name.
- **Arguments**:
    - `newUsername` (string)

---

## 🚀 How to use in AI Extensions
Add the following to your `cline_mcp_settings.json` or `mcp_config.json`:

```json
{
  "mcpServers": {
    "codeshare": {
      "command": "dotnet",
      "args": [
        "run",
        "--project", "E:/CodeShare/CodeShare.Api/CodeShare.Api.csproj",
        "--",
        "--mode", "both",
        "--user", "YourName"
      ]
    }
  }
}
```
*Note: Using `--mode both` ensures the AI can use these tools while teammates can still send you files via the API.*
