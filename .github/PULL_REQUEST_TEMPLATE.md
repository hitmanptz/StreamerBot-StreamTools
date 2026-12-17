## Summary

<!-- Describe what this pull request adds or changes, including any new Streamer.bot triggers, actions, or data files used by the module. -->

## Linked Issue

<!-- Link the feature issue opened for this module (e.g., Closes #42). -->
Closes #

---

## Pre-Review Checklist

### Issue & Branching
- [ ] A `feature` issue was opened describing this module prior to development.
- [ ] This branch follows the `<issue-id>-your-branch-name` convention (or was created directly from the GitHub issue).

### Streamer.bot 1.0 Compatibility
- [ ] Code compiles cleanly against `.NET Framework 4.8.1` (`net481`) and **C# 7.3** without `.NET 5+` APIs or C# 8.0+ syntax.
- [ ] Module code avoids direct `CPH` calls and interacts with Streamer.bot via `ToolContext` or static helper methods invoked from `CPHInline.cs`.
- [ ] Tested locally inside **Streamer.bot 1.0+** with `StreamTools.dll` loaded via Common References.
- [ ] Background tasks, file I/O, and WinForms UI updates are thread-safe.

### Module Structure & `manifest.json`
- [ ] All module files are organized under `src/Modules/<ModuleName>/`.
- [ ] `src/Modules/<ModuleName>/manifest.json` is present and valid JSON with `name`, `version`, `author`, and `collaborators`.
- [ ] `./scripts/build-release.ps1` completes locally with zero manifest validation or build errors.
- [ ] The new module appears properly in both the main tab bar and the **About** tab.

---

> **Note:** New module integrations are reviewed and analyzed by **@HitmanptZ** prior to merging into `main` and publishing a new `StreamTools.dll` release.