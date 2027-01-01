# Roadmap

## Now

## Later
- [ ] FEAT-023 (partial) multi-root workspace folder support
- [ ] FEAT-017 English/German localization
- [ ] FEAT-019 accessibility pass
- [ ] FEAT-014 AI chat sidebar with diff-based accept/reject
- [ ] FEAT-020 minimap / sticky scroll / breadcrumbs
- [ ] FEAT-012 macros
- [ ] FEAT-015 spell checking
- [ ] FEAT-021 plugin system
- [ ] FEAT-022 cross-platform printing, FEAT-024 settings import/export
- [ ] FEAT-013 follow-ups: workbench colors beyond the editor surface
- [ ] Share imported TextMate themes: free announcement draft in SHARE.md

## Done
- [x] FEAT-004 Named session snapshots (`sessions/*.json` under `AppPaths`; File → Session save/open/delete; captures tabs, carets, dirty/untitled buffers, split state, and the current single workspace root; automatic `session.json` restore unchanged)
- [x] FEAT-010 split editor (shared `TextDocument` across both panes via `SplitDocumentViewModel`; vertical/horizontal, optional sync scroll/cursor, close pane keeps buffer + undo; `Ctrl+Alt+V/H/W`)
- [x] FEAT-013 custom themes / import TextMate themes (.tmTheme + VS Code JSON; persistent `themes/` library; View → Theme and Preferences → Appearance)
- [x] FEAT-013 follow-ups: theme `include` files and `semanticTokenColors` (relative includes flattened on import; semantic colors mapped to TextMate scopes; failures fall back to the original file)
- [x] FEAT-013 follow-ups: binary `.tmTheme` import (`bplist00` converted to JSON) and live watch of the `themes/` library (View → Theme refreshes; missing active custom theme falls back to Dark)
- [x] FEAT-009 LSP foldingRange, documentHighlight, selectionRange (Fold All uses server ranges when advertised; occurrence highlight prefers documentHighlight; expand/shrink selection `Shift+Alt+Right` / `Shift+Alt+Left`)
- [x] FEAT-005 LSP completion depth (`completionItem/resolve`, docs popup, `textEdit` / bounded snippets / `additionalTextEdits`)
- [x] FEAT-002 Diff engine + Compare view (Compare with Saved / Compare Files; side-by-side + unified; `Ctrl+Alt+D` / `Ctrl+Alt+C`)
- [x] FEAT-001 True multi-cursor (`MultiCursorEnabled` default on; Preferences opt-out; large files skip; independent carets, column insert)
- [x] FEAT-006 Problems/Diagnostics dock (aggregate publishDiagnostics; click-to-navigate; Ctrl+Shift+M)
- [x] FEAT-008 LSP signature help (`textDocument/signatureHelp`; `(`/`,` + Ctrl+Shift+Space)
- [x] FEAT-016 Portable mode (`XPad-data` beside exe; MSIX stays on AppData; no auto-migrate)
- [x] FEAT-018 tests for FileTreeViewModel + DockLayoutService/Sanitizer (+ AppPaths)
- [x] FEAT-018 remaining test gaps (PdfExportService, PrintService, EditorThemeService, LspManager)
- [x] FEAT-011 Find/replace in selection (`Alt+L`; multi-line selection auto-enables; presets still Later)
- [x] FEAT-007 MainWindowViewModel decomposition into File/Search/Lsp/Edit/View/Session partials (no behavior change)
- [x] FEAT-003 Explorer write ops: new file/folder, rename, delete-to-recycle-bin, copy/move, context menu
- [x] 0.5.x shipped (through 0.5.18)
