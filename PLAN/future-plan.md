# CodeShare — Future Feature Plan

## Phase 1: Git-Aware Shares

### Goal
Show git metadata (branch, last commit) for shared folders and allow browsing files from any branch without checking it out on the teammate's machine.

### Features

#### 1.1 — Git Info on Share Cards
- New server endpoint: `GET /api/shares/git-info/{alias}`
- Returns: current branch name, last commit hash, last commit message, last commit date
- Server runs `git rev-parse --abbrev-ref HEAD` and `git log -1 --format=...` on the share's local path
- WPF: Display branch name + last commit as a badge/subtitle on each share card in the Teammates tab
- Graceful fallback if the share folder is not a git repo (just hide git info)

#### 1.2 — Branch Listing
- New server endpoint: `GET /api/shares/git-branches/{alias}`
- Returns: list of local branch names (from `git branch --list`)
- WPF: Dropdown/selector in the share detail area to pick a branch

#### 1.3 — Read-Only Branch Browsing
- New server endpoint: `GET /api/shares/git-tree/{alias}?ref={branch}`
- Uses `git ls-tree -r --name-only {ref}` to list files at a specific ref
- Builds a TreeNode structure from the output
- New server endpoint: `GET /api/shares/git-file/{alias}?ref={branch}&path={file}`
- Uses `git show {ref}:{path}` to read file content at a specific ref
- **No checkout happens** — the teammate's working directory is never touched
- WPF: When a non-current branch is selected, the tree and viewer switch to git-ref mode

### Constraints
- All git operations are **read-only** — no `git checkout`, `git pull`, or any write operations on the remote machine
- Branch switching only changes what the viewer displays, never the actual working directory
- Git commands run server-side only; the client just consumes API responses

---

## Phase 2: Folder Comparison (Local vs Remote)

### Goal
Link a local project folder to a teammate's shared folder and see a comparison view — which files differ, which are extra on either side, which are missing — without downloading the entire share.

### Features

#### 2.1 — Link Local Folder to Remote Share
- WPF: New "Compare" button on a share card
- Opens a folder picker to select a local folder
- Stores the link in memory (not persisted — it's a session-level action)

#### 2.2 — Tree Diff View
- Fetch remote tree via existing `GET /api/shares/tree/{alias}`
- Build local tree using existing `FileService.BuildTree()` logic (reused client-side)
- Compare both trees to produce a diff list:
  - **Added** (remote only) — files the teammate has that you don't
  - **Removed** (local only) — files you have that the teammate doesn't
  - **Modified** (both exist, different content) — needs content hash comparison
  - **Unchanged** (both exist, same content)
- For "modified" detection: add file size + last-modified timestamp to the TreeNode model, or use a lightweight hash endpoint

#### 2.3 — Comparison UI
- New view mode in the Teammates tab (or a separate "Compare" tab)
- Left column: tree diff with color-coded indicators
  - Green (+) for remote-only files
  - Red (-) for local-only files
  - Yellow (~) for modified files
  - Gray for unchanged
- Filters: show all / added only / removed only / modified only
- Click a modified file → side-by-side diff view (local content vs remote content)

#### 2.4 — Content Diff
- For modified files, fetch remote content via existing `TryGetFileContentAsync`
- Read local file content from disk
- Display side-by-side or inline diff using a WPF diff viewer
- Options: AvalonEdit with diff highlighting, or a custom diff rendering control

### Efficiency
- Tree comparison is metadata-only — no file content fetched until the user clicks a specific file
- Optional: add a `GET /api/shares/tree-with-hashes/{alias}` endpoint that includes file size + content hash (MD5/SHA256) per file, so modified detection doesn't require fetching full content
- Only code/text files are compared — binary files show as "binary differs" without content diff

---

## Implementation Priority

| Priority | Feature | Complexity | Depends On |
|----------|---------|-----------|------------|
| 1 | Git info on share cards (1.1) | Low | New endpoint + UI badge |
| 2 | Branch listing (1.2) | Low | 1.1 |
| 3 | Tree diff view (2.2) | Medium | TreeNode model extension |
| 4 | Comparison UI (2.3) | Medium | 2.2 |
| 5 | Read-only branch browsing (1.3) | Medium | 1.2 + new git-tree endpoint |
| 6 | Content diff (2.4) | High | 2.3 + diff rendering |

---

## Open Questions

- Should the folder link (Phase 2) be persisted across sessions, or session-only?
- Should the tree-with-hashes endpoint use file size only (fast) or content hash (accurate but slower)?
- Should branch browsing (Phase 1.3) be available in the comparison view too (compare your local folder against a specific branch)?
