# Web Chatbot Image Processor (WCIP) Change Log 📋

## v1.0.6 *(current)* 🆕

#### 🚀 New Features:
- Added **Maximum rejects per conversation** (default: 1; 0 disables the limit). After the configured number of finally rejected images, the next image starts in a fresh conversation. The rejected image is not submitted again. Sequential prompting already isolates each original in its own conversation.
- Added **Retry failed jobs on queue start** (disabled by default) for both single-prompt and sequential processing. Previously failed jobs are skipped unless enabled or explicitly requeued; sequences requiring review retain their existing protection.
- Added History grid context menu commands to show the source or selected downloaded image in File Explorer, including archived originals.

#### 🛠️ Fixes:
- Classify explicit image policy warnings concerning fraudulent or deceptive activities as Rejected instead of Failed, including warnings that suggest the decision may have been an error.
- Fixed the mismatched background in disabled framed text fields, including the archive destination field.

#### 🌟 Improvements:
- Moved Chrome executable to the first setup row and reduced setup panel height with aligned path buttons and tighter vertical spacing.
- Standardized action buttons and prompt/history selectors to the compact Browse button height, with font and DPI scaling.
- Shortened setup and sign-in controls, and simplified the chatbot mode selector with a trailing dropdown chevron to reduce unnecessary horizontal space.
- Reduced the default window size to the calculated minimum width and an 800-pixel height at 100% display scaling.
- Migrated to .NET 10 and updated NuGet package dependencies.
- Balanced the initial Processing and History preview splitters at 50/50 to provide more room for the history image controls.
- Renamed the Settings tab to display the active chatbot provider (for example, ChatGPT settings).

## v1.0.5

#### 🛠️ Fixes:
- Fixed Gemini waiting until the response timeout before recognizing explicit textual refusals when image download controls and completion markers are absent.

#### 🌟 Improvements:
- Separated explicit folder discovery from queue processing. **Scan folder** registers new or changed images, while **Start queue** processes only eligible history records in the selected source collection without rescanning. Deleted records remain excluded until explicitly scanned again, including after restarting WCIP.
- Missing, inaccessible or changed source files are skipped without submitting requests; use **Scan folder** to register changed content. Existing archived originals can still be requeued.

## v1.0.4

#### 🛠️ Fixes:
- Fixed Grok queues stopping when scrolling, resizing or automatic page updates temporarily unmount and remount conversation messages. Confirmed message identities and response-local download verification are preserved independently of the rendered viewport.
- Fixed Grok queues stopping when provisional user and assistant message identifiers change during response generation, particularly in Expert mode.
- Fixed premature queue interruptions caused by transient Grok message identity and ordering inconsistencies.
- Fixed Grok automatic downloads failing when the same generated image is represented by multiple image tiles and download controls within a completed response.
- Fixed Grok attachment verification failing when uploaded images are converted to a different file format or extension.
- Removed obsolete alternative-image handling to ensure consistent queue eligibility, download recovery, status transitions and original file movement for all successfully generated images.

## v1.0.3

#### 🚀 New Features:
- Added case-insensitive filename navigation in History using letter and digit keys. Repeated presses cycle through matching filenames. Press **Home** or **End** to jump to the first or last displayed row.
- Added a sortable **Index** column to identify and navigate history records.
- Right-click an image in Processing or History to open it in File Explorer with the file selected. History also supports opening the displayed image in the default editor, including either side of Compare.
- Requeue or mark selected History records as completed or rejected directly from the row context menu, even while a queue is running. The currently processing image is protected from manual changes.
- Delete selected History records using the **Delete** key or row context menu, without deleting their associated image files. A history backup is automatically created before removal.

#### 🛠️ Fixes:
- Fixed indefinite response monitoring hangs when Chrome becomes unresponsive or crashes, preventing the queue cancellation and application shutdown from getting stuck.
- Manual history changes are now saved and displayed immediately, without waiting for the current image generation to finish. Records deleted or marked as completed or rejected are skipped by the running queue.
- Showing an image in File Explorer now allows Windows to reuse an existing window displaying the same folder and select the requested file.
- Fixed Meta AI automatic downloads when the generated image is available through its Download button but the browser preview is broken or missing.

#### 🌟 Improvements:
- History selection, image previews, row indices and statistics are automatically refreshed after record removal.
- The window title displays the three-part application version.
- Removed the distracting tooltip over the History image preview.
- Clarified that History totals count all saved records, including earlier revisions and previously scanned folders, rather than only files in the current input folder.

## v1.0.2

#### 🚀 New Features:
- Added **sequential prompting**: run multiple prompts on each original in the same conversation, optionally reattach the original for each step, and configure each step's follow-up independently.
- Switch between single-prompt and sequential modes without losing saved prompts. Give prompts optional titles, reorder them, and choose whether to download intermediate images or only the final result.
- Browse and compare individual saved prompt results in History.
- Resize the image preview and prompt editor independently using the new Processing splitter.

#### 🛠️ Fixes:
- Requeue previously archived originals without manually moving them back; they retain their natural filename order.
- Fixed generated-image selection in History so a newly saved result is available for viewing, comparison and opening even when older prompt records contain no download.
- Restored Activity Log status colors for sequential prompt messages.

#### 🌟 Improvements:
- Improved dark-themed selectors with mouse-wheel and keyboard navigation, consistent dropdown behavior and prompt action icons.
- The Activity Log starts at its minimum height to leave more room for prompts.
- Processing displays compact session statistics beside the progress bar, while History displays overall provider totals.

## v1.0.1

#### 🚀 New Features:
- Added an optional **Prevent system sleep** checkbox to keep Windows awake while the processing queue is active, including quota waits. Normal power management resumes when processing finishes or stops.

#### 🛠️ Fixes:
- Corrected the minimum window width to keep the display controls on a single row, including the new sleep prevention checkbox.

#### 🌟 Improvements:
- ChatGPT is now the default provider for new installations. Providers are listed alphabetically, and existing saved selections are preserved.

## v1.0 🔄

Initial Release.
