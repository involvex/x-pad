# Changelog













## 0.5.22 - 2027-01-01

- feat(editor): add split editor with shared document (FEAT-010)
- feat(theme): import binary tmTheme files and watch the themes library
- docs: add complete v0.5.21 user documentation and restructure README
- feat(editor): enable true multi-cursor by default
- feat(theme): resolve include files and semanticTokenColors
- test: cover remaining FEAT-018 service gaps
## 0.5.21 - 2026-12-30

- chore: mark FEAT-013 done on the roadmap
- feat(theme): import TextMate and VS Code JSON themes
- feat(lsp): add foldingRange, documentHighlight, and selectionRange
- feat(lsp): deepen completions with resolve, docs, and snippets
- feat(editor): add compare with saved and compare files
## 0.5.20 - 2026-12-22

- fix(editor): preserve multi-caret sessions and limit column insert
- feat(editor): add feature-flagged true multi-cursor prototype
## 0.5.19 - 2026-12-20

- feat(tabs): add pinned sticky tabs first in list
- feat(lsp): Problems dock and signature help
- feat(core): portable XPad-data mode and dock layout tests
## 0.5.18 - 2026-12-13

- feat(editor): find and replace within a captured selection
- refactor(ui): split MainWindowViewModel into domain partials
## 0.5.17 - 2026-12-07

- feat(editor): auto-reload clean files changed on disk
- fix(explorer): fall back to permanent delete off Windows
- feat(explorer): harden write ops and add FileTree/FileService tests
- feat(explorer): write ops via context menu (new/rename/delete/copy/move)
- docs: add feature suggestions and phased roadmap
## 0.5.16 - 2026-12-05

- feat(lsp): format document via textDocument/formatting
## 0.5.15 - 2026-12-05

- feat(lsp): run command-only code actions via executeCommand
## 0.5.14 - 2026-12-03

- feat(lsp): apply WorkspaceEdit create, rename, and delete
## 0.5.13 - 2026-12-03

- feat(editor): find next/previous of selection with Ctrl+F3
- fix(editor): focus SearchPanel input when opening find/replace
## 0.5.12 - 2026-11-28

- feat(lsp): resolve workspace symbols with URI-only locations
- chore(cursor): add hybrid Avalonia project rules
- docs: add Microsoft Store badge to README and docs site
## 0.5.11 - 2026-11-27

- feat(lsp): go to symbol in workspace via workspace/symbol

## 0.5.10 - 2026-11-26

- feat(lsp): rename symbol via prepareRename and WorkspaceEdit
- fix(terminal): clear Process mid-flight to avoid MaxScrollback NRE
- feat(lsp): resolve code actions that omit edit until follow-up
## 0.5.9 - 2026-11-26

- fix(ai): show ghost via Avalonia overlay instead of Caret layer
- feat(ai): VS Code-style Accept bar and italic ghost text
- fix(ai): draw ghost preview on caret layer with status preview
- fix(ai): render ghost text and make Tab accept it
- fix(ai): harden Kilo free auth and null-content retries
- fix(ai): keep kilo-auto/free and raise reasoning token budget
- fix(ai): use kilo-auto/small and add AI debug log panel
- fix(ai): tolerate invalid Kilo keys on free models
- fix(ai): clear stuck suggesting status and raise token budget
- feat(ai): add OpenAI-compatible ghost-text completions
## 0.5.8 - 2026-11-25

- fix(startup): init status timer before workspace restore
## 0.5.7 - 2026-11-25

- perf(session): restore tabs after first paint without blocking startup
- perf(lsp): send incremental didChange when the server supports it
- perf: cut typing, search, and session I/O jank
- feat(ui): add File → New Window with independent tabs
- docs: add Microsoft Store listing URL
## 0.5.6 - 2026-11-24

- feat(ui): fix favorites, explorer home, menus, and unsaved session restore

## 0.5.5 - 2026-11-24

- feat(ui): add Hacker/AMOLED/GitHub themes and VS Code shortcuts

## 0.5.4 - 2026-11-23

- fix(ui): restore dock explorer, terminal, and document tabs

## 0.5.3 - 2026-11-23

- feat(ui): add dockable shell and Preferences Shortcuts
- ci(store): gate Store submit via env, not job if secrets

## 0.5.2 - 2026-11-23

- ci(store): submit MSIX to Partner Center on release tags
- feat(publish): add app screenshots
- fix(terminal): await shell launch after emulator is ready
- docs: add GitHub Pages site and deploy workflow
- added workflow permission
- feat(store): add MSIX pack script and skip GitHub updates when packaged

## 0.5.1 - 2026-11-22

- feat(lsp): code actions with Ctrl+. text edits

## 0.5.0 - 2026-11-22

- feat(lsp): Find References with Shift+F12
- feat(lsp): go to definition and document outline

## 0.4.0 - 2026-11-22

- test: add workspace/disk-search smoke script
- feat(workspace): Open Folder, explorer tree, and Find in Folder
- feat(workspace): add WorkspaceService, DiskSearch, and folder CLI args
- Document 0.3 features and approve the 0.4 workspace sketch.

## 0.3.0 - 2026-11-22

- Add search, recovery, and file-fidelity improvements for 0.3.
- Find/replace in open tabs (regex, whole word, replace all); encoding re-decode incl. UTF-16 BE
- Read-only buffers, crash recovery, live file watching, 8 MB large-file guard, per-tab word wrap

## 0.2.4 - 2026-11-22

- test(ClosedTabSnapshot): replace hardcoded Windows path with temp path
- ci: remove --no-build from dotnet test step
- ci: run tests in Release configuration matching build
- ci: add GitHub Actions workflow for build and test
- Restructure preferences and menus, add GitHub Releases updater.

## 0.2.3 - 2026-11-22

- Add release script to bump version, changelog, tag, and push.
- Add per-buffer tab indent, external formatter, and bun link launcher.
