# Changelog

## 0.1.2 — 2026-09-08

- Label each catalogue card Planned, Available or Installed, independently of update and runtime status.
- Show planned packages in purple with a description and View Plans link. Hide release versions, progress and package actions until there is a release.
- Exclude planned entries from individual/bulk metadata checks and installation. Installed packages retain their Installed label even if their catalogue entry is still planned.
- Show catalogue counts for all three states and add per-card availability checks for released packages that are not installed yet.

## 0.1.1 — 2026-09-08

- Check installed Git branches directly and preserve their configured reference during updates, so an older catalogue snapshot cannot replace live package availability.
- Read private repository metadata through the existing Git credential helper when public GitHub metadata is inaccessible. Keep a shallow, blob-filtered bare metadata cache under Library without checking out package assets or requesting credentials in the UI.
- Compare package versions, Git revisions and package folder contents. Older versions/revisions are not offered as updates; unchanged package contents remain current even when repository commits differ.
- Clear failed/cancelled metadata results and require a verified source before offering installation. Retain catalogue pins for release installations and explicit commit-based release updates.
- Automatically check every catalogue card on opening and refresh; recheck after package operations finish.
- Add green, orange, blue and red package cards with version numbers, Git revisions, check times, animated activity bars and per-package queue/results across reload.
- Defer package confirmations until Odin layout completes and display version warnings once.
- Add regression coverage for source selection, version/revision differences, stale metadata, queue progress and Odin repainting.

## 0.1.0 — 2026-09-08

- Implement the Odin Brick Manager with cached documentation catalogue, actual installed inventory, individual and bulk package controls, compatibility confirmations, visible operation history and retry.
- Coordinate package requests and real self-update across Unity assembly reload; remove settings only after confirmed successful package removal.
- Provide runtime registration, dependency-aware start/stop, retained settings, scoped capabilities and events.
- Require the Documentation package, Odin Inspector and Quantum Console; add explicit developer-console setup without distributing third-party assets.
- Add behaviour tests, controlled private package fixtures and actual integration/player validation tooling.
