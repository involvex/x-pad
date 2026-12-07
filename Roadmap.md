# X-Pad Roadmap

Working agreement (from AGENTS.md): one shippable batch per release, branch from
`cursor/`, open a **draft PR**, never commit/push directly to `main`, run
`dotnet test` + the daily-driver smoke checklist before merge, cut the release with
`pwsh scripts/release.ps1`, and keep README/CHANGELOG/docs site in sync.

## 0.6.0 — Foundations & file management
Goal: make the codebase safe to extend and the explorer useful.
- FEAT-007 MainWindowViewModel decomposition (partial classes, no behavior change)
- FEAT-003 Explorer create/rename/delete/copy/move + context menu
- FEAT-011 Find/replace in selection
- FEAT-016 Portable mode
- FEAT-018 tests for FileTreeViewModel + DockLayoutService/Sanitizer
Exit: `dotnet test` green, `smoke-workspace.ps1` green, draft PR.

## 0.7.0 — Editing power
Goal: close the biggest daily-driver gaps versus Notepad++/VS Code.
- FEAT-001 True multi-cursor (prototype caret model first; feature-flag behind settings)
- FEAT-006 Problems/Diagnostics dock
- FEAT-008 LSP signature help
Exit: multi-cursor exercised manually (typing, column insert, undo); new xUnit tests
for caret controller; `smoke-cli.ps1` green.

## 0.8.0 — Compare & sessions
Goal: file comparison and project-level session switching.
- FEAT-002 Diff engine + side-by-side Compare view (Compare with Saved, Compare Files)
- FEAT-004 Named sessions + multi-root workspace roots
- FEAT-018 tests for diff algorithm and session serialization
Exit: diff tested on CRLF/LF and BOM files; session round-trip with dirty buffers.

## 0.9.0 — Language-server depth
Goal: make completions and navigation feel modern without new dependencies.
- FEAT-005 completionItem/resolve, docs popup, LSP snippets
- FEAT-009 foldingRange, documentHighlight, selectionRange
- FEAT-023 (partial) multi-root workspace folder support
Exit: verified with typescript-language-server and pyright; graceful no-op when unsupported.

## 1.0.0 — Polish & trust
Goal: a stable, accessible, well-documented release.
- FEAT-013 custom themes / import TextMate themes (all 7 built-ins preserved)
- FEAT-017 English/German localization
- FEAT-019 accessibility pass
- FEAT-018 remaining test gaps (PDF, Print, Theme, LspManager)
- Docs refresh: README, docs/, site/ screenshots
Exit: full smoke checklist, zero known crashes in crash.log, release notes published.

## Post-1.0 (candidates, not committed)
- FEAT-014 AI chat sidebar with diff-based accept/reject
- FEAT-010 split editor
- FEAT-020 minimap / sticky scroll / breadcrumbs
- FEAT-012 macros
- FEAT-015 spell checking
- FEAT-021 plugin system (only if demand justifies the complexity)
- FEAT-022 cross-platform printing, FEAT-024 settings import/export

## Risks
- FEAT-001 and FEAT-010 touch AvaloniaEdit internals — spike before committing a date.
- FEAT-002 must preserve encoding/BOM/EOL fidelity via `FileService`.
- FEAT-007 is a prerequisite for parallel work; keep it behavior-neutral and review carefully.
- Terminal/ConPTY NRE regression (`AGENTS.md` learned fact) — re-check after each UI batch.
