# Changelog

## [Unreleased]

### Added
- Build Tool: GitHub releases can go to a separate repository, such as a public releases-only one for a private project. The release tags that repository's default branch, and the version tag is pushed to origin at the built commit.
- First person controller: a Custom locomotion mode on `FpcManager` that keeps your own `FPCLocomotionBase` component. The other modes still swap in their own.
- First person controller: `FPCCamera.SetRotation` turns the player at once, for respawns and teleports.
- Effect library: `EffectLibrary.Play("ID", position, direction, strength)` plays effect prefabs by ID from the object pool, set up like the audio library.
- Audio library: `PlayFollowing` keeps a sound at a moving Transform, `Stop` ends every sound with an ID before its clip is over, and the play calls take a volume multiplier.
- Audio profiles: `avoidRepeats` never picks the same clip twice in a row. Off by default.

### Fixed
- SDF shapes compile on Unity 6.7, which removed `Graphic.useLegacyMeshGeneration`.
- `FPCInteraction`, `ControllerRumbleListener` and `ObjectPooler` import `UnityEditor` only in the editor.

## [1.2.0] - 2026-10-26

### Added
- Releases are tagged. Every package shares one version and one `vX.Y.Z` tag, so a project pins the whole suite to the same commit.
- `DNExtensionsMenu.Root` (`DNExtensions/`), the one place menu items are rooted. Utilities holds the public one; Helpful Editor and Build Tool keep an internal copy since they depend on nothing.
- `com.danielnoam.buildtool`: the build window from ElectroGrid, made generic. Builds Android and Windows from Build Profiles, runs `[BuildCheck]` project checks, signs Android releases with a keystore kept off the repository, and uploads to a folder, GitHub Releases, itch.io (butler) and Steam (SteamPipe). Build and Settings tabs; per-machine settings stay on each computer.
- MCP tools for AI agents: `MCP/Editor` assemblies in every package, built only when `com.unity.pipeline` is installed, exposing Game View capture, inspector buttons, AutoGet population, Quick Navigation history, scene notes, audio IDs, object pools and ScriptableObject values/events as `unity` CLI commands and MCP tools.
- MCP Game View recording: `dn_start_recording`, `dn_stop_recording` and `dn_recording_status` drive the Helpful Editor recorder, in Real Time or Unity Recorder mode, with optional size, fps, quality, a duration that stops the take by itself, and starting (and leaving) play mode around it.
- MCP Asset Store library: `dn_store_refresh`, `dn_store_categories`, `dn_store_list`, `dn_store_download`, `dn_store_download_status` and `dn_store_import` browse everything the signed-in user owns (filed under its deepest category, cached in `Library/DNExtensionsMCP`), download single packages, whole categories, search matches or everything missing through the Package Manager's download manager, and import downloaded packages.
- Game View recording takes per-take options (`GameViewRecordingOptions`) that fall back to the Game View settings, and reports where the last take was saved.

### Changed
- All packages are versioned together; each one moved to 1.2.0.
- Every DNExtensions editor menu item moved from **Tools → DNExtensions** to its own **DNExtensions** menu in the top bar.

### Fixed
- Build Tool: a build requested from outside the editor (`BuildRequestWatcher`) no longer waits for the editor to get focus; it starts through the main thread's synchronization context instead of `delayCall`.
- Saved recordings outside `Assets` (the default `Recordings` folder among them) no longer try to import and ping a file the AssetDatabase cannot see.

## [1.1.0] - 2026-10-06

### Added
- `[Foldout("Name")]` / `[EndFoldout]` collapsible inspector groups, nestable with `"Parent/Child"`.
- `[EndIf]`: `ShowIf`, `HideIf`, `EnableIf` and `DisableIf` now act as blocks over the following fields when an `[EndIf]` closes them. Without one they still affect only their own field.

### Fixed
- Enum conditions compared the enum index instead of its value, so enums with explicit values never matched.
- Conditions can now point at plain non-serialized fields.
- `[ReadOnly]` re-enabled the GUI after drawing instead of restoring the previous state.
- Top-level lists with a conditional attribute are hidden as a whole instead of only their elements.

## [1.0.0] - 2026-03-04

### Added
- Initial public release