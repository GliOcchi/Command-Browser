# Verification record — 0.2.3 — 2026-11-02

User evidence: moving between native item icons causes the main FPS drop. The 0.2.2 log records browser Tick means of 0.016–0.039 ms and maxima of 2.283–3.767 ms, with two filter passes in the reported windows. Opening callback bodies took 241.2 ms first and about 110–116 ms later; the first own Capture was 23.0 ms. These figures do not measure downstream canvas/GPU work. The user's screenshots also show a quality Predatory Instincts granting attack speed, yet the Attack Speed button returned zero matches.

Source inspection: the native TooltipController destroys/recreates its root when the provider changes. The stock tooltip-provider OnUpdateSelected repeatedly requests display. LookingGlass adds content during picker setup, and ItemQualities variants have separate internal names. The optional Quality catalog provides GetItemIndexOfQuality and a QualityTier.None enum value (None is -1 in the inspected version). No addon or other-mod source/config was changed.

0.2.3 unifies inferred button/query categories, resolves quality base metadata read-only, preserves explicit overrides, and adds a configurable 80 ms unscaled settle delay scoped to providers inside an active supported Command menu. The original native tooltip request is retained/retried after settling, with existing content/hooks. Pending requests are discarded when invalid or when closing/rebuilding/losing focus. Zero delay restores immediate native requests; optional integration failures fail open.

Executed locally: Release compilation; query/completion/input/Alt regressions; Predatory Instincts Attack Speed button/query parity using quality metadata fixtures; explicit category precedence and base-effect inheritance checks; stable-hover/repeated-request/target-change/zero-delay/reset policy checks; compiled-IL no-choice/no-option/no-inventory/no-time-scale mutation checks and installed-game member/type visibility checks. The installed Quality lookup and None metadata are checked without executing its runtime catalog. Package manifest/required files/embedded DLL are verified before delivery.

Not executed: Unity/native tooltip timing or event-ordering tests for this release, actual quality catalog invocation in-game, FPS comparison, or game/client/controller combinations. No FPS fix or complete cause attribution is claimed. Existing deterministic build/lock configuration is retained; no second-directory run or vulnerability audit is repeated.

Only CommandBrowser source/package and its own Solo-profile installation are changed. LookingGlass Extensions, the HUNK addon, OmniSprint, ItemRecommender, Quality and all other-mod files/configurations remain unchanged. Local installation keeps a backup and is skipped if the game is running. Nothing is uploaded/published.

## SevenUI 1.3.0

Command Browser 0.2.6 patches the audited SevenUI assembly in memory. The patch reuses full-grid height measurements for hover changes on Command pickers. The selected description and stats still render immediately. SevenUI rebuilds and non-hover layouts refresh the measurement. In-game performance and layout remain pending.
