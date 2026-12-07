# X-Pad — Feature Suggestions

Analysis basis: v0.5.16 (commit 575df1c). Impact/Effort are relative to this
codebase; Confidence is how sure the gap is real, not how likely it is to ship.

## High Priority

| ID | Category | Description | Impact | Effort | Confidence |
|---|---|---|---|---|---|
| FEAT-001 | Feature | True multi-cursor editing (independent carets, simultaneous typing, column insert) | High | High | 85% |
| FEAT-002 | Feature | Compare files: diff buffer vs saved file and two arbitrary files | High | Medium | 90% |
| FEAT-003 | Feature | Explorer write ops: new file/folder, rename, delete-to-recycle-bin, copy/move, context menu | High | Medium | 95% |
| FEAT-004 | Feature | Named session snapshots + multi-root workspaces (Save/Load Session As) | Medium | Medium | 85% |
| FEAT-005 | Optimization | LSP completion depth: `completionItem/resolve`, docs popup, snippet insertion with tab stops | Medium | Medium | 90% |
| FEAT-006 | Feature | Problems/Diagnostics dock aggregating published diagnostics | Medium | Low | 90% |
| FEAT-007 | Maintainability | Split `MainWindowViewModel.cs` (3,866 lines) into partial command groups/services | High | Medium | 95% |

### Details

**FEAT-001 — True multi-cursor.** Current: `Ctrl+D`/`Ctrl+Shift+L` use
`Editor/OccurrenceSelectionController.cs` (same selection expanded to all matches).
Proposed: a `MultiCaretController` holding independent carets; typing/selection
commands apply to all; `Shift+Alt+Insert`/`Alt+Enter` for column insert. Extend
`KeyBindingCatalog` only after deciding gestures, keeping VS Code parity.
Why: explicit learned preference for Notepad++/VS Code habits (`AGENTS.md`).
Risk: AvaloniaEdit's single-caret assumptions — prototype early.

**FEAT-002 — Diff/compare.** Current: no diff code in the repo. Proposed:
`Services/DiffService.cs` (line-level LCS/Myers), `ViewModels/DiffViewModel.cs`,
`Views/DiffWindow.axaml(.cs)`, commands "Compare with Saved" and "Compare Files…",
side-by-side + unified output, reuse editor theme colors.
Why: the single most expected tool in a Notepad++ replacement.

**FEAT-003 — Explorer write ops.** Current: `ViewModels/FileTreeViewModel.cs`
exposes only `Roots`/`Reload`/`LoadChildren`. Proposed: commands
`NewFileCommand`, `NewFolderCommand`, `RenameCommand`, `DeleteCommand` (send to
recycle bin), `CopyCommand`, `MoveCommand`, `RefreshCommand`; context menu in
`Views/FileTreePanel.axaml`; route disk writes through `FileService`/`WorkspaceService`
so watchers and exclusions stay consistent.
Why: an explorer you can't write to forces users back to Explorer.

**FEAT-004 — Named sessions.** Current: one `session.json` + `LastWorkspacePath`
(`Models/AppSettings.cs:51`). Proposed: `%APPDATA%/XPad/sessions/*.json`,
File → Session → Save/Load/Delete, multiple workspace roots per session,
keep crash recovery semantics unchanged.
Why: natural extension of existing restore with low concept overhead.

**FEAT-005 — Completion depth.** Current: `LspClient.CompletionAsync`
(`LspClient.cs:301`) sends no completion context; `LspModels.cs:39` has no
`documentation`, `insertTextFormat`, `additionalTextEdits`, or resolve call.
Proposed: add fields + `completionItem/resolve`, render docs in a popup,
insert LSP snippets with tab stops, honor `insertReplaceEdit`.

**FEAT-006 — Problems dock.** Current: squiggles only (`Editor/DiagnosticMarkers.cs`,
`LspClient.cs:818` `publishDiagnostics`). Proposed: `ViewModels/Dock/ProblemsToolViewModel.cs`
with file/line/severity list, click-to-navigate, filter by severity, clear on close.
Why: high value, low risk, fits the existing Dock shell.

**FEAT-007 — Decompose MainWindowViewModel.** Current: 3,866 lines, ~116
`[RelayCommand]`. Proposed: `partial class` files grouped by domain
(`MainWindowViewModel.File*.cs`, `.Search*.cs`, `.Lsp*.cs`, `.Ai*.cs`,
`.View*.cs`, `.Session*.cs`), no behavior changes, one file per PR slice.
Why: every feature above touches this file; doing this first lowers regression risk.

## Medium Priority

| ID | Category | Description | Impact | Effort | Confidence |
|---|---|---|---|---|---|
| FEAT-008 | Feature | LSP signature help / parameter hints | Medium | Low | 95% |
| FEAT-009 | Feature | LSP foldingRange + documentHighlight + selectionRange | Medium | Medium | 95% |
| FEAT-010 | Feature | Split editor (same buffer side-by-side, sync scroll/caret) | Medium | High | 90% |
| FEAT-011 | Feature | Find/replace in selection + saved regex presets | Medium | Low | 95% |
| FEAT-012 | Feature | Macro record/play (keystroke + command sequence) | Medium | Medium | 85% |
| FEAT-013 | Feature | Custom theme editor + import VS Code TextMate themes (keep all 7 built-ins) | Medium | Medium | 90% |
| FEAT-014 | Feature | AI chat sidebar: explain/refactor selection with accept/reject diff preview | Medium | High | 80% |
| FEAT-015 | Feature | Spell checking (language selectable, custom dictionary) | Medium | Medium | 85% |
| FEAT-016 | Feature | Portable mode: settings/session beside the executable | Low | Low | 95% |
| FEAT-017 | Feature | Localization (English/German UI resources) | Medium | Medium | 85% |
| FEAT-018 | Testing | Cover PdfExportService, PrintService, DockLayoutService/Sanitizer, FileTreeViewModel, EditorThemeService, LspManager | Medium | Low | 95% |
| FEAT-019 | Accessibility | Keyboard nav for file tree, AutomationProperties names, high-contrast theme | Medium | Medium | 90% |

### Details (condensed)

- **FEAT-008/009**: extend `Services/Lsp/LspClient.cs` (no such methods today);
  add matching parsers in `Services/Lsp/` and xUnit tests alongside the existing
  `Lsp*ParserTests.cs`.
- **FEAT-010**: Dock shell exists; add a split document view model rather than a
  second window, sharing the same `TextDocument` instance from `DocumentViewModel`.
- **FEAT-011**: scope `OccurrenceSearch`/`FindInOpenTabsWindow` to the selection range.
- **FEAT-012**: reuse `KeyBindingCatalog` ids + a `MacroService` in `Services/`.
- **FEAT-013**: build on `Services/EditorThemeService.cs`; never remove Dark default
  or Dark/Light/System/Monokai/Hacker/AMOLED/GitHub themes.
- **FEAT-014**: build on `Services/Ai/OpenAiChatClient.cs`; stream to a dock tool,
  reuse FEAT-002 diff view for accept/reject.
- **FEAT-015**: abstraction needed for cross-platform; Windows spellchecker first,
  graceful no-op elsewhere (same degradation policy as LSP).
- **FEAT-016**: add `StorageMode` to `AppSettings`, resolve `%APPDATA%/XPad` vs
  `./XPad-data` in one settings-path provider; update README + smoke docs.
- **FEAT-017/019**: resource files + `AutomationProperties` in `Views/*.axaml`.
- **FEAT-018**: tests must avoid real user paths — follow `ClosedTabSnapshotTests`
  temp-path convention.

## Low Priority / Exploratory

| ID | Category | Description | Impact | Effort | Confidence |
|---|---|---|---|---|---|
| FEAT-020 | UI | Minimap, sticky scroll, breadcrumbs | Medium | Medium | 80% |
| FEAT-021 | Architecture | Plugin/extension system (C# or script) | High | High | 70% |
| FEAT-022 | Platform | Cross-platform printing (Windows-only today via `System.Drawing.Common`) | Low | Medium | 95% |
| FEAT-023 | LSP | Multi-root workspace folders, dynamic capability registration, `workspace/didChangeConfiguration` | Medium | High | 90% |
| FEAT-024 | Sync | Settings/favorites export-import (JSON) | Low | Low | 95% |

## Explicit non-goals (keep the product lightweight)

- Full IDE project/solution management, debugger, integrated build.
- Bundling language servers or AI models (keep them optional and configured).
- Replacing the TextMate grammar stack with a custom lexer.
