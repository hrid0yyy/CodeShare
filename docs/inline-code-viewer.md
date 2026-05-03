# Inline Remote Code Viewer

## Overview

The Inline Remote Code Viewer allows users to browse and read code files from a teammate's shared folder directly within the Teammates tab — without downloading anything to disk. Content is fetched over HTTP into memory and displayed with syntax highlighting in a split-panel layout.

---

## How It Works

When you select a teammate and one of their shares, the file tree appears on the left side of a resizable split panel. Each code file in the tree has three action buttons:

| Icon | Action | Description |
|------|--------|-------------|
| Eye | **View** | Fetches the file content and displays it inline in the right panel with syntax highlighting |
| External link | **Pop Out** | Opens the file in a separate `FilePreviewWindow` (original behavior) |
| Arrow down | **Download** | Downloads the file to a local folder on disk |

### Layout

```
+------------------+-------------------------------+
| Teammates List   | Shares from Alice             |
|                  | [default] [project-x]         |
|   Alice  (.31)   +---------------+---------------+
|   Bob    (.42)   | File Tree     | Code Viewer   |
|                  |  src/         | filename.cs   |
|                  |   App.cs      | 1| using ...  |
|                  |   Main.cs     | 2| namespace  |
|                  |  README.md    | 3| {          |
+------------------+---------------+---------------+
```

The divider between the file tree and code viewer is a `GridSplitter` — drag it to resize either panel.

---

## Supported File Types

The viewer supports syntax highlighting for the following extensions:

| Language | Extensions |
|----------|-----------|
| C# | `.cs` |
| XAML | `.xaml` |
| XML | `.xml`, `.csproj`, `.sln` |
| JavaScript/TypeScript | `.js`, `.ts`, `.json` |
| HTML/CSS | `.html`, `.css` |
| SQL | `.sql` |
| Python | `.py` |
| Go | `.go` |
| Rust | `.rs` |
| Java | `.java` |
| C/C++ | `.cpp`, `.c`, `.h`, `.hpp` |
| Markdown | `.md` |
| Plain text | `.txt`, `.yaml`, `.yml`, `.toml`, `.sh`, `.bat`, `.ps1`, `.graphql`, `.dockerfile`, `.gitignore`, `.editorconfig` |

Files with unsupported extensions will have the View button disabled.

---

## Size Limit

Files larger than **500 KB** are rejected before their content is read. The viewer displays a friendly error message with the file's actual size. This prevents memory exhaustion and UI freezes when encountering large generated files or binaries.

---

## Permission Model

The inline viewer reuses the existing `AllowDownload` permission on shares. If a share has `AllowDownload = false`, the View button is disabled alongside the Download button. No files are written to disk during viewing — content exists only in memory.

---

## Architecture

### Files Added

| File | Purpose |
|------|---------|
| `CodeShare.Wpf/Helpers/LanguageHelper.cs` | Shared utility for file extension detection and AvalonEdit language mapping |
| `CodeShare.Wpf/Views/CodeViewerControl.xaml` | Reusable inline code viewer UserControl |
| `CodeShare.Wpf/Views/CodeViewerControl.xaml.cs` | Code-behind handling content display, loading, error, and placeholder states |

### Files Modified

| File | Change |
|------|--------|
| `CodeShare.Core/Interfaces/IProjectServices.cs` | Added `TryGetFileContentAsync` to `IPeerService` |
| `CodeShare.Core/Services/PeerService.cs` | Implemented `TryGetFileContentAsync` with Content-Length size guard |
| `CodeShare.Wpf/ViewModels/TeammatesViewModel.cs` | Added inline view state properties and `ViewFileInlineCommand` |
| `CodeShare.Wpf/Views/TeammatesView.xaml` | Split file tree row into tree + viewer with GridSplitter |
| `CodeShare.Wpf/Views/TeammatesView.xaml.cs` | Wired ViewModel property changes to CodeViewerControl |
| `CodeShare.Wpf/Views/FilePreviewWindow.xaml.cs` | Refactored to use shared `LanguageHelper` |

### Data Flow

```
User clicks View
    -> TeammatesViewModel.ExecuteViewInline()
        -> PeerService.TryGetFileContentAsync(teammate, share, path)
            -> HTTP GET http://{ip}:8000/api/shares/download/{alias}?path=...
            -> Check Content-Length <= 500KB
            -> Read response as string (in memory only)
        <- Returns (content, null) or (null, error)
    -> Sets ViewedFileContent / ViewError properties
    -> PropertyChanged fires
        -> TeammatesView.OnViewModelPropertyChanged()
            -> InlineViewer.SetContent(fileName, content)
                -> Sets AvalonEdit TextEditor.Text and SyntaxHighlighting
```

### CodeViewerControl States

The `CodeViewerControl` has four visual states managed by its public methods:

| Method | State | When |
|--------|-------|------|
| `ShowPlaceholder()` | "Select a code file to view" | No file selected, or share/teammate changed |
| `ShowLoading(true)` | "Loading..." | HTTP request in progress |
| `SetContent(name, content)` | Syntax-highlighted code | File fetched successfully |
| `ShowError(message)` | Error icon + message | File too large, network error, or server error |
