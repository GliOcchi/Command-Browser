# Changelog

## 0.2.6

- Keep SevenUI 1.3.0 Command details immediate while reusing the grid height during hover changes.

## 0.2.5

- Add a width adjustment grip when the toolbar is unlocked and save the width per profile.
- Use muted panels, pale outlines and cool highlights inspired by the native picker.
- Dismiss the active browser with Esc. Hide the native Cancel control and suppress the LookingGlass any-key closer while the browser is active.

## 0.2.4

- Add a lock button to the search toolbar. Unlock and drag the icon to move the toolbar. The position and lock state persist between sessions.

## 0.2.3

- Fix category-button/query disagreement: infer the same category flags from recognized effect metadata for both, while respecting explicit category overrides.
- Resolve ItemQualities variants to their registered base item through its optional read-only catalog API, inheriting base categories/effects and searchable descriptions. Do not guess suffixes or change offered pickups/indices. This covers cases such as rare Predatory Instincts missing from Attack Speed.
- Defer native Command tooltip requests until the same item is stable for 80 ms by default, reducing instantiate/destroy churn when crossing icons. The timer is unscaled; full native/LookingGlass/Quality content is retained. Set TooltipSettleDelaySeconds=0 for instant native behavior. Other menus are unaffected.
- Retry a settled request only if its provider remains selected/under the mouse; cancel pending work on rebuild, close or focus loss. The optional delay fails open if integration is unavailable.
- Record native tooltip-provider binding counts/timing separately from the browser frame timer. Later layout/rendering and tooltip-root construction are outside that binding measurement.
- Add category parity/override/inheritance and hover-delay regressions plus optional verification of the installed Quality API metadata. FPS benefit and actual in-game filtering/rendering have not been verified for this build.

## 0.2.2

- Keep supported Command menus open when Left/Right Alt is held/released or the game loses focus. A bounded two-frame return grace prevents Alt+Tab residue from triggering LookingGlass's any-key closer. Its normal behavior for other keys is retained outside search/grace.
- Release only browser text focus on application focus loss, preserving search/filter state and native prompt participation. Browser gameplay capture is inactive while the application is unfocused. Native Escape/Cancel behavior remains intact.
- Cache the native window reference and avoid assigning unchanged toolbar position/size every frame, reducing unnecessary UI work without changing filter/selection logic.
- Add native display-callback timing and a browser-only frame-time summary on close. No native item hover/tooltips or other-mod settings are changed.
- The observed 0.2.1 first Capture was 26.1 ms (6.3 metadata, 13.8 UI, 6.0 filtering). The user clarified the remaining hang is smaller than one second but recurring, with an uncertain hover-FPS drop. Cause and runtime improvement remain unverified.

## 0.2.1

- Refine the existing UI with a wider search field, consistent button feedback, warm accent/caret colors, clearer counts and an explicit highlighted suggestion rail. The close control is now ×; Escape still invokes native Cancel.
- Prepare normalization, query/completion code, a cached font and detached inactive browser controls during RoR2Application.onLoad. Never instantiate a native picker or acquire input ownership during preparation.
- Remove runtime compiled-regex generation while preserving the existing normalization pattern.
- Log browser-owned first/slow opening times split into metadata, UI and filtering. This does not measure native or other-mod work.
- Existing filters, completion, native choices and input gating are preserved. The user confirmed 0.2.0 functional but reported a roughly one-second first-opening hang; the available log does not establish its cause. In-game latency improvement and the new visuals remain unverified.

## 0.2.0

- Default to a compact search bar. The Filters toggle reveals/hides category buttons and persists the preference; returning to compact mode clears hidden category filters.
- Add has:effect queries, aliases, AND clauses, comma alternatives, exclusions and quoted phrases. Existing plain search remains available.
- Add up to five autocomplete previews from current picker item names and known effect names. Click or Enter completes search text; Up/Down changes the highlighted suggestion. Return never submits a native item choice.
- Keep other query clauses when completing a name/effect, quote completed item names, deduplicate preview labels and retain all separate native buttons/indices.
- Add curated bleed/collapse/burn/barrier/shield rules, localized English/Portuguese description fallback, exact effect registration API and optional effects TSV overrides. Narrow classification is extensible and intentionally incomplete.
- Clamp toolbar placement in screen coordinates to avoid the clipped top edge reported in the user's 0.1.2 screenshot.
- Add local query/completion regression checks. Version 0.1.2 was confirmed working by the user; the new 0.2.0 UI and keyboard interactions have not been tested in-game.

## 0.1.2

- Remove gameplay-wide locking while the Command menu is open. Protect only focused search and toolbar mouse presses, with the existing short release barrier.
- Keep the toolbar inside the native picker hierarchy and use its existing canvas. Remove the independent canvas/raycaster that could display a detached bar when the original UI was hidden.
- Wait for native display creation before showing the toolbar. Drive browser updates from the persistent plugin, initialize the result counter immediately, and release capture for hidden/stale UI.
- Add Close and Escape actions that invoke only the native Cancel button. Escape also works when the native window is invisible.
- Add local regression checks for focused, idle, hidden and stale input ownership.
- Gate after the driver's FixedUpdate rather than patching PollButtonInput directly, which reported IL-hook failures in the user's modpack log.
- The user's 0.1.1 screenshot/log confirmed a visible toolbar without the native grid and apparent input lock; the exact cause of native-grid invisibility was not established. Version 0.1.2 has not been tested in-game.

## 0.1.1

- Fix the runtime MethodAccessException caused by referencing the private nested ButtonBuffer type through publicized reference assemblies. Use a cached reflection delegate to the game's aggregate suppression method instead.
- Extend static verification to check containing-type visibility, generic arguments, method signatures and local variables. The new check rejects the shipped 0.1.0 DLL against the installed game.
- Recognize the native Command panel prefab as well as CommandCube controller names, and add a display-lifecycle fallback for attachment.
- Anchor the toolbar to the owning HUD canvas instead of the picker's potentially zero-sized/animated root.
- Inherit the parent's UI object layer and root canvas sorting layer so the UI camera can render and raycast the new toolbar.
- Log supported panel attachment and skipped picker names for diagnosis.
- Input error reproduced from the user's Solo-profile log; 0.1.1 gameplay behavior remains unverified.

## 0.1.0

- Implement manual Command search, eight category toggles, ANY/ALL combination, shown/selectable counts and reset.
- Filter native buttons visually without rebuilding option arrays or replacing native selection callbacks.
- Add catalog metadata support, tag-name fallback, TSV classification overrides and registration API.
- Add owner-scoped input protection and optional LookingGlass close-on-input integration.
- Add pinned build, dependency locks, static checks and Thunderstore packaging.
- Initial build/static verification only. In-game and combined-mod compatibility testing pending.
