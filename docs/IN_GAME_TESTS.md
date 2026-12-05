# Short game checklist — 0.2.0 — not executed

1. Open Command: the compact bar should be completely inside the screen. Type part of an offered item name. Verify up to five name previews, Up/Down navigation, click/Enter filling text, and that Enter grants nothing. Try has:ble then complete has:bleed, combine has:damage and -has:burn, and Reset. Only manual native-icon clicks should choose items, including modded/late-grid choices with LookingGlass sorting. Locked choices remain locked.
2. Toggle Filters between compact and expanded, combine categories and ANY/ALL, return to compact and reopen to verify the saved layout. Use search in a paused menu and with the movement-on-focused-UI mod; skills must not trigger while typing/clicking autocomplete. Escape must release normally, without detached UI or lingering controls. Check toolbar/dropdown visibility at the usual resolution/UI scale.
3. When convenient, repeat a manual filtered choice as host and remote client and verify the received item. Controller/split-screen needs a separate pass if used. Do not claim these combinations tested before running them.

Report the plugin/game/mod versions, query or completion action and relevant log if anything fails. These are planned checks, not test results.

## 0.2.1 first-opening check — not executed

From a fresh game launch, compare the first and second Command menu opening. Check the new spacing/highlight/close control while verifying one existing query and completion still behave normally. If the first opening stalls, collect the `Browser preparation during loading` and `Browser opening` lines from LogOutput.log. The opening numbers measure this plugin's Capture stages, not the entire menu-opening chain. Do not infer a one-second fix from the local build/static checks.

## 0.2.2 focused checks — not executed in-game

Open Command, tap both Alt keys and Alt+Tab away/back with search focused and unfocused. The same menu/query/filters should remain; typing should work after clicking the field again. Ordinary keys should leave the picker open. Escape should dismiss it. Unlock the toolbar, drag the right-hand grip, relock and reopen to check the saved width. Verify a manual choice still grants the clicked item.

For the remaining short hang/hover-FPS issue, compare first/later openings and hover over a few native icons without typing. Collect Browser opening, Command display callback and Browser frame summary lines after closing. These isolate browser-owned CPU work, not other tooltip/rendering costs. Do not claim an FPS or latency fix from local tests alone.

## 0.2.3 targeted game checks — not executed

Select Attack Speed in the same uncommon/quality Command menu from the screenshot. Predatory Instincts must remain visible; compare with has:attackspeed, verify one quality variant and make a manual choice to confirm the same quality is received. Check a category override if used.

Move rapidly across item icons, then stop on one. A full native tooltip should appear after roughly 80 ms; no crossed/hidden item tooltip should appear later. Compare with TooltipSettleDelaySeconds=0 on another run if the FPS drop persists. Check keyboard/controller navigation if used, paused menu timing, filtering while a tooltip is pending, Escape and Alt+Tab. Report Command tooltip summary and Browser frame summary lines after closing; these are not GPU/frame-rendering measurements.
