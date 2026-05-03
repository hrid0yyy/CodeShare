# UI/UX Modernization Plan - Fluent Design Migration

**Status:** Implemented
**Completed:** 2026-05-03

## Context

The CodeShare WPF desktop app currently uses a hand-rolled dark theme with ~260 lines of custom styles in App.xaml. While functional, the UI lacks the polish of a native Windows 10/11 app: no Mica backdrop, no smooth animations, standard window chrome, `MessageBox.Show` for all dialogs, and no page transitions. The goal is to adopt **WPF-UI (lepoco/wpfui)** to get native Windows 11 Fluent Design with minimal custom code.

---

## Phase 1: Foundation - Install WPF-UI & Replace Theme

### 1.1 Add NuGet package
**File:** `CodeShare.Wpf/CodeShare.Wpf.csproj`
- Add `<PackageReference Include="WPF-UI" Version="3.*" />`

### 1.2 Replace App.xaml theme
**File:** `CodeShare.Wpf/App.xaml`
- Remove all 260 lines of hand-rolled styles (ModernButton, AccentButton, DangerButton, NavButton, TextBox, CheckBox, ScrollBar templates)
- Replace with WPF-UI theme dictionaries:
  ```xml
  <ui:ThemesDictionary Theme="Dark" />
  <ui:ControlsDictionary />
  ```
- Keep only app-specific semantic brushes (SuccessBackground, SuccessText, DangerBackground, DangerText) as custom overrides

### 1.3 Create legacy brush compatibility dictionary
**New file:** `CodeShare.Wpf/Themes/LegacyBrushes.xaml`
- Map old brush keys (`AppBackground`, `SidebarBackground`, `CardBackground`, `TextPrimary`, `TextSecondary`, `BorderBrush`, `HoverBrush`, `SurfaceBrush`, `InputBackground`, `AccentBrush`) to WPF-UI's theme resource keys
- This prevents all views from breaking at once - we'll remove it after all views are migrated

### 1.4 Register WPF-UI services in DI
**File:** `CodeShare.Wpf/App.xaml.cs`
- Add to `ConfigureServices`:
  - `INavigationService` (singleton)
  - `IPageService` -> custom `PageService` (singleton)
  - `ISnackbarService` (singleton)
  - `IContentDialogService` (singleton)
  - `SettingsViewModel` (singleton, new)

### 1.5 Create SettingsViewModel
**New file:** `CodeShare.Wpf/ViewModels/SettingsViewModel.cs`
- Move settings logic out of SettingsView code-behind into a proper ViewModel
- Properties: `DeveloperName`, `CurrentTheme`
- Commands: `SaveCommand`, `ToggleThemeCommand`

### 1.6 Create PageService
**New file:** `CodeShare.Wpf/Services/PageService.cs`
- Implements `Wpf.Ui.IPageService`
- Resolves pages from DI container by type

**Verify:** `dotnet build CodeShare.Wpf` compiles. App launches with WPF-UI theme applied to all standard controls.

---

## Phase 2: MainWindow - FluentWindow + NavigationView

### 2.1 Convert MainWindow to FluentWindow
**File:** `CodeShare.Wpf/MainWindow.xaml`
- Change root element from `<Window>` to `<ui:FluentWindow>`
- Add `ExtendsContentIntoTitleBar="True"` and `WindowBackdropType="Mica"`
- Add `<ui:TitleBar>` in first row
- Replace entire sidebar + content grid with `<ui:NavigationView>`:
  - `PaneDisplayMode="Left"`, `OpenPaneLength="230"`
  - MenuItems: Teammates (`SymbolIcon People24`), My Shares (`SymbolIcon FolderOpen24`)
  - FooterMenuItems: Settings (`SymbolIcon Settings24`)
  - Each item has `TargetPageType` pointing to the page class
- Add `<ui:SnackbarPresenter>` in NavigationView.ContentOverlay
- Add `<ContentPresenter x:Name="RootContentDialog"/>` for ContentDialog support
- Keep TaskbarIcon (tray icon) as-is

### 2.2 Rewrite MainWindow.xaml.cs
**File:** `CodeShare.Wpf/MainWindow.xaml.cs`
- Change base class to `FluentWindow`
- Inject `INavigationService`, `IPageService`, `ISnackbarService`, `IContentDialogService`
- Remove all `NavX_Click` handlers and `SetActivePage` method (NavigationView handles this)
- Wire up services in constructor: `_navigationService.SetNavigationControl(RootNavigation)`, etc.
- Add `SystemThemeWatcher.Watch(this)`
- Keep tray icon logic (OnClosing hide, TrayOpen, TrayExit)

### 2.3 Convert Views to Pages
Rename and convert (class declaration + XAML root element):
- `Views/TeammatesView.xaml(.cs)` -> `Views/TeammatesPage.xaml(.cs)` — `UserControl` to `Page`
- `Views/SharesView.xaml(.cs)` -> `Views/SharesPage.xaml(.cs)` — `UserControl` to `Page`
- `Views/SettingsView.xaml(.cs)` -> `Views/SettingsPage.xaml(.cs)` — `UserControl` to `Page`

Update DI registrations in App.xaml.cs to use new page types (Transient).

**Verify:** App launches with Mica backdrop, NavigationView sidebar with Fluent icons, page navigation works. Old view content displays (may look mixed until Phase 3-4).

---

## Phase 3: TeammatesPage Redesign

### 3.1 Teammate list modernization
**File:** `Views/TeammatesPage.xaml`
- Replace custom ListBoxItem template with WPF-UI styled cards
- Use `ui:SymbolIcon Person24` for avatar fallback
- Better avatar: colored circle based on name hash + initials (keep existing approach but refine sizing/typography)
- Add subtle selection animation

### 3.2 Share cards
- Use `ui:CardControl` for each share card
- Replace text badges ("Download"/"Upload") with `ui:Badge` or styled `Border` with `ui:SymbolIcon` (ArrowDownload20, ArrowUpload20)
- Better visual hierarchy for alias name vs. permissions

### 3.3 File tree
- WPF-UI's ControlsDictionary auto-styles TreeView with Fluent theme
- Replace inline Path geometry icons with `ui:SymbolIcon`:
  - Folder: `Folder24`, File: `Document24`
  - View: `Eye24`, Pop-out: `WindowNew20`, Download: `ArrowDownload24`
- Upload button: use `ui:Button Appearance="Primary"` with `ui:SymbolIcon ArrowUpload24`

### 3.4 Empty states
- Larger `ui:SymbolIcon People48` + descriptive text with secondary color
- Better visual weight and centering

### 3.5 Code-behind updates
**File:** `Views/TeammatesPage.xaml.cs`
- Keep PropertyChanged listener for CodeViewerControl state management
- Keep drag-and-drop handler
- Change base class to `Page`

**Verify:** Select teammate, browse shares, view file tree, inline view code, download file, upload file — all work.

---

## Phase 4: SharesPage + SettingsPage Redesign

### 4.1 SharesPage modernization
**File:** `Views/SharesPage.xaml`
- Form section: Use WPF-UI `TextBox` with `PlaceholderText` property (removes need for Tag workaround)
- Replace `CheckBox` with `ui:ToggleSwitch` for Allow Uploads / Allow Downloads
- "Create Share" button: `<ui:Button Appearance="Primary" Icon="{ui:SymbolIcon Add24}">Create Share</ui:Button>`
- Active shares list: use `ui:CardControl` per share with better layout
- "Stop Sharing" button: `<ui:Button Appearance="Danger">` with confirmation via `ContentDialog`
- Permission indicators: small colored pills with icons

### 4.2 SharesPage code-behind
**File:** `Views/SharesPage.xaml.cs`
- Replace `MessageBox.Show` validation errors with Snackbar (inject `ISnackbarService`)
- Replace "cannot remove default" with Snackbar warning
- Keep Browse folder dialog logic (no WPF-UI replacement for this)
- Replace `MessageBox` for destructive "Stop Sharing" with `ContentDialog` confirmation

### 4.3 SettingsPage redesign
**File:** `Views/SettingsPage.xaml`
- Use WPF-UI settings pattern with cards:
  - **Personalization card**: Display Name input + save
  - **Appearance card**: Theme selector (Light / Dark / System) using `ComboBox` or `RadioButtons`
  - **Network card**: P2P mode, service port (read-only info)
  - **About card**: App name, version, "P2P Collaboration Hub"
- All using `ui:CardControl` or `ui:CardExpander`

### 4.4 SettingsPage code-behind
**File:** `Views/SettingsPage.xaml.cs`
- Bind to new `SettingsViewModel` instead of direct `ISettingsService` access
- Replace `MessageBox` with Snackbar for "Settings saved" feedback

### 4.5 Replace MessageBox in ViewModels
**File:** `ViewModels/TeammatesViewModel.cs`
- Inject `ISnackbarService`
- Replace all `MessageBox.Show` calls:
  - Preview error -> Snackbar (danger)
  - Download success -> Snackbar (success)
  - Upload success -> Snackbar (success)
  - File transfer -> Snackbar (success)

**Verify:** Create share, stop sharing (with confirmation dialog), save settings, toggle theme, see snackbar notifications.

---

## Phase 5: FilePreviewWindow + CodeViewerControl Polish

### 5.1 FilePreviewWindow
**File:** `Views/FilePreviewWindow.xaml`
- Convert to `<ui:FluentWindow>` with `ExtendsContentIntoTitleBar="True"`
- Add `<ui:TitleBar>` showing filename
- Mica backdrop
- AvalonEdit stays as-is (its own theming system)

### 5.2 CodeViewerControl improvements
**File:** `Views/CodeViewerControl.xaml`
- Replace "Loading..." TextBlock with `<ui:ProgressRing IsIndeterminate="True" />`
- Replace Path geometry icons with `ui:SymbolIcon` (Document48 for placeholder, ErrorCircle24 for error)
- Language badge: use `ui:Badge` control

### 5.3 AvalonEdit theme alignment
- Keep explicit dark background (#1E1E1E) and text color (#D4D4D4) on AvalonEdit — it ignores WPF-UI theme
- Ensure surrounding chrome (header bar, borders) uses WPF-UI theme resources

**Verify:** Open file preview window, see Mica backdrop. Loading spinner shows. Error states display correctly.

---

## Phase 6: Animation, Polish & Cleanup

### 6.1 Page transitions
- Configure NavigationView: `TransitionDuration="200"` and `TransitionType="FadeInWithSlide"`
- Built-in to WPF-UI, no custom code needed

### 6.2 Remove legacy resources
- Delete `Themes/LegacyBrushes.xaml` (all views migrated by now)
- Remove its MergedDictionary reference from App.xaml
- Verify no remaining references to old brush keys

### 6.3 Typography audit
- Ensure consistent size scale across all pages:
  - Page titles: 28px (handled by NavigationView header)
  - Section headings: 16px SemiBold
  - Body: 14px Regular
  - Captions: 12px Regular

### 6.4 Final testing
- Test all 3 pages end-to-end
- Test Mica backdrop on Win10 (graceful fallback) and Win11
- Test system tray minimize/restore
- Test theme switching (Light/Dark/System)
- Test drag-and-drop file transfer
- Test all Snackbar/ContentDialog replacements

**Verify:** Run `dotnet build CodeShare.Wpf && dotnet run --project CodeShare.Wpf/CodeShare.Wpf.csproj`. Full end-to-end test of all features.

---

## Files Summary

| File | Action |
|------|--------|
| `CodeShare.Wpf.csproj` | Add WPF-UI package |
| `App.xaml` | Replace theme with WPF-UI dictionaries |
| `App.xaml.cs` | Register WPF-UI services + new ViewModel |
| `Themes/LegacyBrushes.xaml` | NEW (temporary compat, deleted in Phase 6) |
| `Services/PageService.cs` | NEW |
| `ViewModels/SettingsViewModel.cs` | NEW |
| `MainWindow.xaml` | Rewrite: FluentWindow + NavigationView |
| `MainWindow.xaml.cs` | Rewrite: navigation service wiring |
| `Views/TeammatesView.xaml(.cs)` | Rename to TeammatesPage, redesign |
| `Views/SharesView.xaml(.cs)` | Rename to SharesPage, redesign |
| `Views/SettingsView.xaml(.cs)` | Rename to SettingsPage, redesign + bind to VM |
| `Views/CodeViewerControl.xaml(.cs)` | Polish (ProgressRing, SymbolIcon) |
| `Views/FilePreviewWindow.xaml(.cs)` | Convert to FluentWindow |
| `ViewModels/TeammatesViewModel.cs` | Replace MessageBox with Snackbar |

## Key Decisions

1. **WPF-UI over hand-rolled**: Provides Mica, NavigationView, Snackbar, ContentDialog, SymbolIcon, theme switching — all for free. Eliminates ~260 lines of custom styles.
2. **Pages instead of UserControls**: Required by WPF-UI NavigationView. Also enables built-in page transitions.
3. **Snackbar for feedback, ContentDialog for confirmations**: Modern pattern replacing `MessageBox.Show` everywhere.
4. **AvalonEdit keeps own theme**: It doesn't participate in WPF-UI theming, so we keep explicit colors on it.
5. **LegacyBrushes.xaml as bridge**: Allows incremental migration without breaking all views at once.
