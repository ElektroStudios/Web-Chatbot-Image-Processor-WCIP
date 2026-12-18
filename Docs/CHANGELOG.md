# Web Chatbot Image Processor (WCIP) Change Log 📋

## v1.0.3 *(current)* 🆕
#### 🚀 New Features:
- Press a letter or digit while focused on the History grid to jump to the next matching filename. Press **Home** or **End** to jump to the first or last displayed row. The new sortable **Index** column identifies each record in the saved history.
- Right-click an image in Processing or History to open it in File Explorer with the file selected. History also supports opening the displayed image in the default editor, including either side of Compare.
- Requeue or mark selected History records completed or rejected directly from the row context menu, including while a queue is running. The active image is protected, and changes are saved and shown immediately without waiting for image generation to finish.
- Delete selected History records with the Delete key or row context menu, without deleting their image files. A backup is created before removal.
#### 🛠️ Fixes:
- Fixed indefinite response monitoring hangs after Chrome becomes unresponsive or crashes, so the queue can stop and the application can close without waiting indefinitely for the browser.
- Showing an image in File Explorer now allows Windows to reuse an open window for the same folder and select the requested file, instead of launching another Explorer window.
#### 🌟 Improvements:
- The window title displays the three-part application version.
- Removed the distracting tooltip over the History image preview.
- Clarified that History totals count saved records, including earlier revisions, not just files in the current input folder.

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
