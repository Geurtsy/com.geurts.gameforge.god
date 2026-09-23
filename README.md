# Geurts Game Forge God

**Package:** `com.geurts.gameforge.god` · **Version:** 0.6.4 · **Unity:** 6000.3 LTS

God provides Build Forge project setup, the Brick Manager, shared brick lifecycle, settings, logging contracts and optional cooperation between bricks. This is its standalone Unity package repository. The package lives at the repository root.

## Installation

Import your licensed **Odin Inspector** and **Quantum Console** assets first. In **Window → Package Manager → + → Install package from git URL**, install these in order:

```text
https://github.com/Geurtsy/com.geurts.gameforge.documentation.git
https://github.com/Geurtsy/com.geurts.gameforge.god.git#v0.6.4
```

Documentation must resolve to **0.8.1 or newer**. Git must be available to Unity and authenticated for these private repositories. The version tag selects this exact release; use `#main` instead to follow the main branch when checking for updates. No `?path=` argument is required.

Open **Tools → Geurts Game Forge → Brick Manager**, then **Build Forge** for project setup. See [Getting Started](Documentation~/GettingStarted.md) for dependencies, setup, updates and preserved project settings.

## Existing projects

If God is installed from `Geurtsy/GeurtsGameForge.git?path=/Packages/com.geurts.gameforge.god`, add the new Git URL above through Unity Package Manager. This replaces the source for the same package identity. Do not remove God first. Existing settings, assembly identities, asset GUIDs and dependent-brick references are retained.

Older Brick Manager versions restrict catalogue updates to the same repository and package folder, so switching repositories is a one-time explicit operation. Old commit-pinned URLs remain available in the original repository's history. Its `main` branch no longer hosts the package.

## Development

Clone this repository, then use **Install package from disk** and select its root `package.json`. Keep the consuming Unity project separate. The package includes its Editor tests; the existing integration project, validation runners and historical evidence remain in [GeurtsGameForge](https://github.com/Geurtsy/GeurtsGameForge).

Read the consuming project's `GeurtsGameForgeDocumentation/AI_READ_FIRST.md` and its manifest-selected techniques before changing God. Every released update must advance the package version and changelog. [Authoritative guidance and the release catalogue](https://github.com/Geurtsy/GeurtsGameForge_Documentation) are maintained separately.

The package history was extracted from `Geurtsy/GeurtsGameForge` at commit `3d0a2d2fa38c8de74b436144ec711c3002f85081`. The extraction retained all 19 package-history commits and the original package tree before the 0.6.4 release edits.

See [CHANGELOG.md](CHANGELOG.md) for release history.
