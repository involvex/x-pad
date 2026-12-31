# Maintainers: publishing and releasing

End-user install guidance lives in [Getting started](../getting-started.md).
This page is the maintainer release playbook (moved out of the README).

## Windows publish (ZIP)

```powershell
pwsh scripts/publish-win-x64.ps1                      # framework-dependent -> publish/win-x64
pwsh scripts/publish-win-x64.ps1 -Mode selfcontained  # single-file    -> publish/win-x64-sc
pwsh scripts/install-open-with.ps1 -ExePath .\publish\win-x64\xpad.exe
```

- `publish-win-x64.ps1` also writes `xpad.install.json` into the publish
  folder so the in-app updater can match the right GitHub Release asset
  (`xpad-win-x64.zip` or `xpad-win-x64-selfcontained.zip`).
- `install-open-with.ps1` registers per-user **Send to → X-Pad** and
  **Open with** entries; it never replaces `notepad.exe` as the default.

## Microsoft Store (MSIX)

Create an **MSIX or PWA app** product in Partner Center (not EXE/MSI) and
copy the **Product identity** values (package name, `CN=…` publisher,
publisher display name) before packing:

```powershell
# Local sideload (default XPad.Dev identity)
pwsh scripts/publish-msix.ps1 -Install

# Store upload — identity from Partner Center
pwsh scripts/publish-msix.ps1 `
  -PackageName "<identity name>" `
  -Publisher "<CN=... from Partner Center>" `
  -PublisherDisplayName "<publisher display name>"
```

Requirements and rules:

- Needs the Windows 10/11 SDK (`makeappx` / `signtool`).
- Output: `publish/xpad-<version>-win-x64.msix` (template:
  `packaging/windows/AppxManifest.xml`).
- The Store re-signs the package. Do **not** attach the MSIX to GitHub
  Releases — zip releases stay as they are.
- Store/MSIX installs skip the GitHub updater and are updated by the Store.
- Same-version MSIX uploads with different contents fail validation — bump
  the package version after content or publisher/identity changes.
- Listing still needs screenshots, 1:1 box art, a privacy-policy URL
  (<https://involvex.github.io/x-pad/privacy.html>), and the IARC age rating.

## Cut a release

```powershell
pwsh scripts/release.ps1              # patch bump (default)
pwsh scripts/release.ps1 -Bump minor
pwsh scripts/release.ps1 -Version 1.0.0
pwsh scripts/release.ps1 -DryRun
```

`release.ps1` updates `<Version>` in `x-pad.csproj` (About panel),
`package.json`, and `CHANGELOG.md`, pauses for your machine-checked diff,
then commits, tags `vX.Y.Z`, and pushes.

The tag push triggers [`.github/workflows/release.yml`](../../.github/workflows/release.yml)
(or run it manually with a tag input). It tests, builds both zips, and
creates the GitHub Release for the tag.

### Automated Store submission

When these repository secrets are set, the release workflow also packs the
MSIX and submits product `9P88NMM8F1WL` via the Microsoft Store Developer
CLI:

- `PARTNER_CENTER_TENANT_ID`
- `PARTNER_CENTER_SELLER_ID`
- `PARTNER_CENTER_CLIENT_ID`
- `PARTNER_CENTER_CLIENT_SECRET`

If any secret is missing, the Store steps are skipped and zip GitHub
Releases are unchanged. A submission started in the Partner Center UI blocks
`msstore publish` until that in-progress draft is deleted in the dashboard —
the submission API cannot remove portal-created drafts, so delete the draft
there first, then re-run.

## Pre-release checks

```powershell
bun run format        # dotnet format x-pad.slnx
dotnet test
pwsh scripts/smoke-cli.ps1
pwsh scripts/smoke-single-instance.ps1   # skips if xpad already running
pwsh scripts/smoke-workspace.ps1
```

Manual smoke (daily driver): tabs + dirty close, dark theme, syntax
highlight, Find/Replace, find in open tabs/folder, crash recovery after a
kill, Open with → X-Pad.

## Docs site

`site/index.html` is served by GitHub Pages
(<https://involvex.github.io/x-pad/>). Keep its version pill, Store badge
(product `9P88NMM8F1WL`), and shortcut tables in sync with `package.json`,
`Services/KeyBindingCatalog.cs`, and the guides in `docs/` when they change.
