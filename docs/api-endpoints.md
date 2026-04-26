# CodeShare API Endpoints Documentation

This document provides a detailed reference for the RESTful API endpoints exposed by the CodeShare application. These endpoints are primarily used for teammate discovery, file transfers, and managing shares.

## Base Configuration
- **Default Port**: `8000`
- **Default Binding**: `127.0.0.1` (Localhost) - Can be configured to `0.0.0.0` for LAN access.
- **Authentication**: Supports optional Bearer Token authentication via the `Authorization: Bearer <token>` header.

---

## 1. General & Discovery Endpoints

### `GET /api/health`
Checks the health and availability of the CodeShare service.
- **Response**: `200 OK`
- **Body**:
  ```json
  {
    "status": "healthy",
    "timestamp_utc": "2026-04-26T12:00:00Z"
  }
  ```

### `GET /api/teammates`
Discovers other CodeShare peers currently online on the local network.
- **Response**: `200 OK`
- **Body**: Array of teammate objects.
  ```json
  [
    { "name": "refat", "ip": "192.168.1.15" },
    { "name": "sarah", "ip": "192.168.1.20" }
  ]
  ```

### `GET /api/username`
Retrieves the current developer name broadcasted by this instance.
- **Response**: `200 OK`

### `POST /api/username`
Updates the developer name.
- **Body**:
  ```json
  { "username": "NewName" }
  ```
- **Response**: `200 OK`

---

## 2. Default Share Endpoints
These endpoints interact with the `default` root folder (usually `%USERPROFILE%/Documents/CodeShare`).

### `POST /api/upload`
Uploads a file to the default share.
- **Content-Type**: `multipart/form-data`
- **Fields**:
    - `File`: The file content.
    - `Path`: (Optional) Sub-path within the default share.
- **Headers**: `X-Sender-Name` (Optional)
- **Response**: `200 OK` on success, `403 Forbidden` if upload permission is disabled.

### `GET /api/tree`
Retrieves a recursive file tree of the default share.
- **Query Params**: `path` (Optional sub-directory)
- **Response**: `200 OK` (TreeNode structure)

### `GET /api/exists`
Checks if a path exists in the default share.
- **Query Params**: `path`
- **Response**: `200 OK`
  ```json
  { "exists": true, "is_directory": false }
  ```

---

## 3. Virtual Share Endpoints (`/api/shares`)
These endpoints interact with custom-defined virtual aliases.

### `GET /api/shares/discover`
Lists all shares that are accessible to the caller's IP address.
- **Response**: `200 OK`
- **Body**:
  ```json
  [
    {
      "alias": "project-x",
      "path": "C:\\Projects\\X",
      "allow_upload": true,
      "allow_download": true
    }
  ]
  ```

### `GET /api/shares/tree/{alias}`
Retrieves the file tree for a specific virtual share.
- **Path Param**: `alias` - The share name.
- **Query Param**: `path` (Optional sub-directory)

### `GET /api/shares/download/{alias}`
Downloads a file from a specific virtual share.
- **Path Param**: `alias`
- **Query Param**: `path` - Relative path to the file.
- **Response**: `200 OK` (File Stream) or `403 Forbidden` if download permission is disabled.

### `POST /api/shares/upload/{alias}`
Uploads a file to a specific virtual share.
- **Content-Type**: `multipart/form-data`
- **Path Param**: `alias`
- **Fields**: `File`, `Path`
- **Response**: `200 OK` or `403 Forbidden`.

### `GET /api/shares/exists/{alias}`
Checks if a path exists within a specific virtual share.

---

## Security & Audit
All file-transfer and share-browsing attempts are logged in the `AUDIT` logs located at `Documents/CodeShare/logs/codeshare.log`. Failed attempts due to IP restrictions or permission flags are explicitly recorded.
