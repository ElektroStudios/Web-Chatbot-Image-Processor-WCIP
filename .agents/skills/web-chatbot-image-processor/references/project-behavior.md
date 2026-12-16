# WCIP behavior and invariants

## Provider and browser isolation

All providers use separate settings, history and dedicated Chrome profiles. The selected provider persists. Provider changes close the controlled browser, save current settings and load the selected provider's data. Register provider metadata in `ProviderCatalog`; keep unverified workflows calibration-only and never inherit another website's selectors or automation. Do not mix profile directories or history. Keep normal sign-in manual and respect browser and service restrictions. Use local fixtures for regression tests; do not send live requests as ordinary tests.

## Source discovery and processing

- Scan folder discovers source images and reconciles history without invoking browser submissions. Start queue saves/validates settings and runs discovery itself. Stop cancels both. Do not require a manual pre-scan or rely on stale scan results after settings change.
- Respect the recursion checkbox, skip archived output paths and child reparse points, use natural sort and verify that the source still matches its fingerprint before attachment or moving. No UI thread filesystem enumeration or long hashing.
- Keep the existing response verification, refusal handling, service restrictions, download safeguards and conversation rules unchanged during unrelated maintenance. Do not retry a definitive refusal or bypass quota or access restrictions.
- Response timeouts and classified temporary chatbot errors, including the specifically recognized content-access and language-model capability failures, share the per-image `MaxTemporaryRetries` budget. Persist Failed, start a fresh conversation before another submission, and advance after exhaustion. Zero disables retries. Reset the budget for each image, not each conversation. Do not retry the original request after a rejection follow-up; keep technical follow-up failures as Failed. Quota handling and critical failure stops remain independent.
- Match observed English and Spanish capability failures across wording variants and typos (e.g. `lenguage`), using full-response patterns and negative tests to preserve ordinary explanations, and quota classification.
- Keep follow-up eligibility separate from attachment preparation. For eligible follow-ups, send at most one message in the same conversation; reattachment is provider-local, off by default, and uses the original fingerprint, attachment verification and conversation/turn checks.
- Confirm downloads before marking a saved result complete. Never overwrite source/destination files. Preserve MovePending recovery if moving fails or is cancelled before the move.

## Persistence and history

- `%LOCALAPPDATA%\WebChatbotImageProcessor` holds `provider.json`, bounded `activity.log` and the per-provider `settings.json`, `history.json`, `ChromeProfile` and `backups` folders.
- History is JSON, not SQLite. `HistoryStore.UpdateMany` stages a snapshot, writes once through the staging file and publishes the committed list. UI state and current jobs must refer to the committed records. Cancelled or failed discovery must not commit a partial list. Reset is confirmed, provider-local, backed up, and does not change originals, downloads, settings or profiles.
- `ImageJob.ContentHash` holds a prefixed XXH3-128 fingerprint. The old `Sha256` JSON key remains readable; verify the legacy digest before upgrading a matching record. Never reset statuses or silently duplicate completed records during migration. Preserve legacy records for changed or unavailable files.
- Preserve natural sorting, selection, current cell, scroll position and preview state during history refreshes. Resolve moved originals; navigate by job identity, including captured Processing previews if the queue advances. Large batch updates must not block the UI thread or trigger N writes for N rows.

## UI and deployment

- Preserve the Visual Studio-like dark theme, native single-line TextBox behavior, context menus and DPI-aware layouts. Path drops accept one existing folder or one valid Chrome executable, never multiple items. Keep controls designer-loadable and use the shared glyph set.
- Use a framework-dependent Windows x64 publish, with all required Playwright driver files and the prompt resource. Preserve the .NET 8 target unless explicitly instructed otherwise. Do not ship other platform runtimes, local profiles, history or test output.

- Keep meaningful tooltips on every application button, including modal controls. Reset database uses the amber accent; Mark rejected uses IndianRed; Mark completed uses green. Enable bulk history actions only when at least one history row is actually selected and the application is idle. Show the shared blue focus border on native text editors and their framed multiline containers, without custom client-area text painting.

- Keep Activity Log auto-scroll independent of browser auto-scroll. On returning to Processing, scroll to the latest entry only when enabled, after visibility is restored via the existing deferred tab callback; do not steal focus or act on obsolete transitions. Browser post-submit scrolling runs in the response-monitor loop without foreground activation, global input or a fixed queue delay.

- Embed only the optimized 128 x 128 transparent provider PNG assets. The borderless, non-focusable logo sits outside the mode button. Preserve the last focused control per History and Settings tab, including the selected history row and property item, independently of provider switching.
