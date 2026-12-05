# Command Browser

Independent client-side BepInEx plugin for Risk of Rain 2, **version 0.2.3**. Compact search, query filters and autocomplete for manual Artifact of Command selection. Built against RiskOfRain2.GameLibs 1.5.0-r.1 and Unity 2021.3.45.

The working 0.2.2 baseline is preserved. Version 0.2.3 fixes missing category results for quality variants and adds a short native-tooltip settle delay to reduce churn when moving across icons. **In-game filter results and FPS improvement have not been verified for 0.2.3.** See docs/VALIDATION.md for actual evidence and checks.

## Search and autocomplete

The default view is a compact bar. Search localized item/equipment names, descriptions or internal catalog names. Search ignores case, accents and rich-text markup. Normal words remain supported.

| Query | Meaning |
| --- | --- |
| syringe | Name/description/internal name contains syringe |
| has:bleed | Bleed-related effect metadata |
| has:crit | Critical category |
| has:attack-speed | Attack Speed category |
| has:bleed has:damage | Both conditions must match |
| has:bleed,burn | Bleed OR burn |
| has:damage -has:burn | Damage, excluding burn |
| has:sangramento | Portuguese alias for bleed |
| has:"attack speed" | Quoted multiword category alias |
| "Soldier's Syringe" | A literal text phrase |

While typing, up to five suggestions preview matching **names from the current picker**, or known effect names after `has:`. Prefix/substring matches rank first, with simple ordered-character matching for item names. Use Up/Down to change the highlighted row, then **Enter** or click a row to fill that search term. Completion preserves other query clauses and quotes full item names. Duplicate preview names appear once; native duplicate item buttons remain separate.

**Completion only writes search text. It never picks or grants an item.** Select an item manually with its existing native icon button. Enter with no suggestion keeps editing. Empty/unfinished operators show a helpful query message and no results until completed. There is no automatic choice, item queue or inventory grant.

Known completion effects can be suggested even when no current choice matches them; the result counter makes this clear. Item-name suggestions are restricted to the options actually offered, including locked entries. Locked choices stay locked.

## Optional category buttons

Click **Filters +** to expand the eight category buttons: Critical, Attack Speed, Healing, Defense, Mobility, On-Hit/Proc, Damage and Utility. Their Match ANY/ALL toggle controls button-category union/intersection. Query clauses always use AND and are combined with button filters.

Click **Filters −** to return to compact search. This clears hidden button categories and restores ANY so invisible filters cannot keep narrowing results. The layout preference persists in `BepInEx/config/local.commandbrowser.cfg` under `[Interface] ShowCategoryButtons`.

Click the padlock to unlock the search toolbar, then drag the padlock to move it. Click it again to lock it in place. Drag the right-hand arrow while unlocked to adjust the width. Position, width and lock state are saved per profile. Set `[Interface] ToolbarWidth` to `0` to restore automatic sizing. Set `[Interface] ToolbarX` to `-1` to restore automatic placement.

**Reset** clears query and button categories. Press **Esc** to dismiss the picker. Counts show visible/total choices and selectable choices. Incomplete queries report the reason. The bar remains in the original UI hierarchy, and its placement is clamped inside the owning canvas viewport to address the clipped top edge in 0.1.2.

## First-opening preparation and timing

On the normal game-loading completion callback, the plugin prepares its font/glyphs, normalization/query/completion code and a detached inactive copy of its own controls. The copy has no native picker, canvas, prompt, focus or input owner and is destroyed after preparation. A preparation failure is logged and falls back to the normal working menu path. Catalog data is not scanned or cached globally, and classification/locale changes keep their existing behavior.

The first browser capture, and any later capture taking at least 50 ms, logs `Browser opening: own_total=...; metadata=...; ui=...; filter=...`. These timings cover browser work after Capture method entry, not the complete native/third-party menu chain, first JIT entry, or GPU rendering. The earlier log did not time the reported hang; no cause or measured speedup is claimed. If it persists, these phase timings help separate browser work from the remaining opening path.

The user's 0.2.1 log measured one Capture at 26.1 ms: metadata 6.3, UI 13.8, filtering 6.0. That does not by itself explain the whole perceived hang. In 0.2.2, `Command display callback` includes the native callback body and nested browser work, but excludes outer detours and rendering. On close, `Browser frame summary` reports focused browser-update mean/max and filter-pass count. These numbers exclude other mods' tooltip/rendering work and do not establish the cause of hover-FPS loss. No tooltip behavior is disabled or rewritten.

## Classification and modded items

Catalog definitions supply names, localized descriptions, internal IDs and tags for stock and modded pickups. The catalog is used for metadata, never to add choices to a picker.

Broad categories use explicit internal-name rules for common stock items, then recognized ItemTag names, then Utility as a fallback. Both category buttons and has: category clauses also use the same inferred effect-category flags, unless an explicit category TSV/API override takes priority. Narrow synergy coverage is intentionally incomplete. No nonexistent enum member is hard-coded. Recognized tag names include Damage, Healing, Utility, Defense, Mobility, AttackSpeed, Critical and OnHitEffect.

Effect rules distinguish stock bleed from collapse: `BleedOnHit` is bleed, while `BleedOnHitVoid` is collapse. Additional curated rules cover some burn, barrier and shield items. Unknown items infer known effects from whole words/phrases in English or Portuguese descriptions. This is relevance metadata, not an authoritative simulation of item mechanics. Other languages, dynamically generated effects and mod-specific terminology may need explicit rules. Unrecognized `has:custom` terms fall back to whole-phrase matching of searchable text.

Copy the examples from `docs/` into the profile's `BepInEx/config/` to customize:

- `CommandBrowser.categories.tsv`: internal catalog name, TAB, comma-separated category enum flags. Rules replace category inference.
- `CommandBrowser.effects.tsv`: internal catalog name, TAB, comma-separated effect names. Rules replace effect inference; an empty effects cell disables inference for that item. The left field must be the internal name, not the translated display name. Restart to reload.

Mod authors can optionally reference this DLL and register rules after plugin startup and before opening a picker:

```csharp
Classification.Register("MyItem", Category.Critical | Category.OnHitProc);
Effects.Register("MyItem", "bleed", "poison");
```

Use a soft BepInEx dependency on `local.commandbrowser` and isolate optional API calls. Rules refresh when the menu is reopened. Names/queries are local UI data and are not networked.

### Quality variants and category consistency

With ItemQualities installed, the browser resolves a variant to its base ItemDef using QualityCatalog.GetItemIndexOfQuality(itemIndex, QualityTier.None). None is looked up by enum name, not assumed to be numeric zero. Only metadata uses this mapping: the native option, UniquePickup, button object, quality and callback index are retained exactly. Base/variant descriptions are combined for search, and base rules/effects are inherited. Exact variant overrides take precedence over base overrides. If the optional API is unavailable, catalog/description inference remains functional and a warning is logged. No ItemQualities DLL/dependency is bundled or required.

For example, Predatory Instincts quality variants inherit Critical/Attack Speed from the base item, and recognized attack-speed wording also feeds the category buttons. Explicit category None remains authoritative for both buttons and has: category queries. Stock base-effect seeds can gain additional effects from a variant description; explicit effects TSV/API rules remain replacements.

## Tooltip hover performance

The inspected native TooltipController destroys/instantiates a tooltip when its provider changes. The user reports the main FPS drop while moving across items. Version 0.2.3 lets the same native item settle for **80 ms** before forwarding the request, including rapid navigation selections. It keeps the full original native tooltip and all its downstream LookingGlass/Quality integrations; it does not substitute a simplified description or change other-mod settings.

In local.commandbrowser.cfg, [Interface] TooltipSettleDelaySeconds accepts 0–0.3 seconds. **0 restores instant native behavior.** The delay uses real/unscaled time so paused Command menus still work. A pending request is retried only while its provider remains selected or under the mouse and active. Rebuild, close and application focus loss discard pending work. Optional hook/retry failure falls back to native requests rather than disabling the browser.

Command tooltip summary reports provider-bind count/time and retry count, not full tooltip-root construction or later layout/rendering costs. It is a diagnostic for the native body, not a measured FPS guarantee. The 0.2.2 browser-only frame means were 0.016–0.039 ms in the supplied log; that does not exclude indirect canvas work or identify all tooltip costs. The new delay is intended to reduce rapid churn; the actual FPS benefit remains untested in-game.

## Compatibility and input

LookingGlass sorting maps, tooltips and item counters stay on their original native buttons. The browser reads the panel's final options and allocator order after setup. Filtering only hides/reveals existing button objects and adjusts visual navigation. It does not rebuild, sort or rewrite the offered options, availability, pickup data or click callbacks.

LookingGlass's raw-key closer is suspended while editing search or pressing the toolbar. CleanestHud clusters and global assets are not modified. Time scale, native participant state and Command Pause Remade protection buffs remain owned by the game/pause mod.

Command Browser suppresses the LookingGlass any-key closer while its Command picker is active. Alt+Tab releases text focus and preserves the open picker. Press Esc while the game is focused to invoke native cancellation.

Input protection is owner-scoped and limited to focused search or a held toolbar click, plus a short two-frame release barrier. Hidden/stale UI cannot hold the normal gameplay gate. Existing abilities and unrelated mods that directly activate skills from raw input remain outside this gate. The new 0.2.3 metadata and tooltip behavior still need in-game validation.

Only normal CommandCube/native CommandPickerPanel identities are adapted. Scrappers, potentials, crafting and rebirth are excluded. This release targets mouse/keyboard; controller text entry and split-screen are unverified. English UI labels use localized game item text. HUNK/LookingGlass/OmniSprint are not required dependencies; neither OmniSprint nor the HUNK addon is modified.

## Installation

Install the [RoR2 BepInExPack](https://thunderstore.io/c/riskofrain2/p/bbepis/BepInExPack/) and import `CommandBrowser-0.2.3.zip` as a local mod into the intended Gale/r2modman profile, replacing the older CommandBrowser package. Restart the game. Manual installation: place only `CommandBrowser.dll` in that profile's `BepInEx/plugins/CommandBrowser/`. Keep one installed copy.

The manifest requires `bbepis-BepInExPack-5.4.2122`. No game, Unity or Harmony reference DLLs are bundled. To disable, set Enabled=false in `local.commandbrowser.cfg` and restart, or remove this plugin DLL.

## Build and checks

Install .NET SDK **8.0.428** and PowerShell 7. From this directory run:

```powershell
./build.ps1
# Optional read-only verification against the installed game's member surface:
./build.ps1 -GameAssembly 'E:/Programas/Steam/steamapps/common/Risk of Rain 2/Risk of Rain 2_Data/Managed/RoR2.dll'
```

The script restores locked dependency versions/content hashes, builds Release, runs the small verifier and creates `dist/CommandBrowser.dll` plus `dist/CommandBrowser-0.2.3.zip`. The first restore needs the NuGet/BepInEx feeds in NuGet.Config; later restores can use cache. If vulnerability feeds cannot be reached, `-OfflineAudit` disables only that network audit, retaining locked restore and compiler/static checks. This flag was used locally; no vulnerability-audit result is claimed.

The package contains README, changelog, manifest, license, 256x256 PNG, documentation and `BepInEx/plugins/CommandBrowser/CommandBrowser.dll`, following [Thunderstore packaging rules](https://wiki.thunderstore.io/mods/packaging-your-mods). Nothing is published automatically. See docs/ARCHITECTURE.md, docs/VALIDATION.md and docs/IN_GAME_TESTS.md for design, actual verification and remaining game checks.
