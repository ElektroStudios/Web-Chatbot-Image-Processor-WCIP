# User Guide

[Back to README](../README.md) · [Getting Started](GettingStarted.md) · [Settings Reference](Settings.md)

## Processing tab

The activity log starts at its minimum height; drag its horizontal splitter to expand it. The prompt and history selectors and the provider menu toggle closed when their opening button is clicked again.

The **Processing** tab shows **Session** statistics (unique source jobs admitted to a processing queue since WCIP started, for the selected provider) alongside the progress bar. The **History** tab shows totals for all records in that provider's persistent history. Both count current image-job states, not individual prompts or attempts. History can contain more records than the current source folder because it retains earlier file revisions (path plus fingerprint) and records from previous source folders. Pending means explicitly Pending; Other includes failures, quota waits, generated-only and in-progress jobs. The progress bar refers only to the current or last queue run.

| Control | Purpose |
| :--- | :--- |
| Change mode | Select a chatbot and load its own settings and history. |
| Source folder / Include subfolders | Select the input directory and whether to scan nested directories. |
| Output folder / Open downloads | Select and open the destination for generated images. |
| Prompt sequence | Select, add, remove, reorder and name the prompts applied to each source image. The Prompt and Rejection follow-up tabs edit the selected step. |
| Automatically download generated AI images | Save a verified generated image to disk. |
| Prevent system sleep | Keep Windows awake while the queue is active, including quota waits. |
| Move source images after successful download | Archive eligible originals after their output has been saved successfully. |
| Scan folder | Discover new or changed images and update History without submitting requests. |
| Start queue / Stop | Process eligible history records in the selected source collection without scanning, or request cancellation. |
| Sign in (normal Chrome) / Open Chrome / Close Chrome | Manage the provider's dedicated Chrome session. |
| Codegen… | Open the Playwright Inspector for recording and inspecting controls. |

You can drag a single folder onto a directory field or a single Chrome executable onto its path field. The scanner recognizes JPG/JPEG, PNG, WebP, BMP, GIF, AVIF, HEIC and HEIF; actual upload and preview support depend on the provider and image decoder.

## Processing workflow

**Scan folder** discovers images in the selected source folder (including nested directories if enabled) and compares their paths and content fingerprints with the provider's persistent history. New or changed images are registered; existing matching records keep their processing states. No requests are submitted.

**Start queue** loads only eligible records already in History whose original paths belong to the selected source collection. It does not enumerate the folder or add files, even after restarting WCIP. A scan is needed only to discover new or changed images. Missing, inaccessible or changed files are skipped and reported when encountered before processing; the recorded content fingerprint is checked before attaching a file. Changes during an active submission or sequence can still stop processing to preserve response and file integrity. If there are no eligible records, WCIP reports this without opening Chrome. The queue submits eligible requests in sequence, verifies the corresponding response, and optionally downloads the result. A new conversation is opened when the configured image request limit is reached.

Enable **Prevent system sleep** before starting an unattended queue if you want to avoid automatic Windows sleep. The display may still turn off. The request is released when the queue ends or stops; it does not block manual sleep, shutdown, restart or enforced power events.

Keep the browser available during processing. Avoid manual edits, navigation or simultaneous submissions in the automated session: they can invalidate the association between the original image, its message and the generated result.

## Prompt sequences

Uncheck **Enable sequential prompting** to process only prompt 1 (including its own follow-up) without deleting any additional prompts. Check it again to restore the full sequence. The mode is saved per provider. A sequence with one prompt uses the original single-prompt processing workflow. To create a multi-step sequence, select the first prompt, enter its text, and click **Add** to create another. Use **Remove**, **Up**, or **Down** to manage the order. The optional title identifies a step in the editor and history. Each provider keeps its own sequence.

| Setting | Meaning |
| :--- | :--- |
| Attach original image | Always enabled for the first step; optional for later steps. When off, only the new text is sent in the existing conversation. Refer explicitly to the previous generated image when editing it. |
| Rejection follow-up | Each step has its own optional follow-up text, enable checkbox and independent original-image attachment checkbox. It uses the existing eligibility rules and is attempted at most once for that step. Use follow-ups for requests permitted by the service; do not treat a content refusal as a technical failure. |
| Download intermediate images | With automatic downloads enabled, save every generated stage when checked, or only the final stage when unchecked. Output names include the step number, such as `landscape_P02_ChatGPT_…png`. |

For example, the first prompt can turn a photograph into a watercolor illustration; the next can ask to change the sky of the previously generated illustration without reattaching the original. A third step can reattach the original to create another variation. The provider retains the conversation context even when the original is attached again, so the prompt should say which image it refers to.

A multi-step sequence starts a fresh conversation for each source and advances only after the current step has a verified generated result. The number of normal steps must fit the configured **Image requests per conversation** limit; rejection follow-ups are tracked separately, as in single-prompt mode. Editing is disabled while the queue is active. The original is moved only after the entire sequence and its requested downloads succeed.

> [!IMPORTANT]
> Earlier results are not automatically regenerated to recover a later failed step. A confirmed first-step temporary error can use the existing retry budget in a fresh conversation. Later errors, timeouts, final rejections and unverified submissions stop the sequence; the history retains its stage outcomes and saved files. A quota notice before the next submission can pause the sequence in the same conversation. Quota after preparation or an attempted submission may require review instead of an automatic retry.

Select a multi-step history row and choose a stage from the output selector to inspect its status and compare its saved image with the original. An unsaved stage has no local generated preview. Reopening WCIP does not automatically resume a partially submitted sequence: review its conversation first. Explicitly requeueing the record restarts from prompt 1 and clears the previous stage references, but does not delete downloaded files. The within-run temporary-error retry workflow is unchanged.

## History tab

The history records the source path, filename, content fingerprint, status, submission attempts, timestamp, diagnostic details, conversation URL and downloaded path. A recorded archive path is used when the original has been moved. Multi-prompt jobs additionally store each stage’s status, attempt count, conversation URL and downloaded path; the main Downloaded file field points to the latest saved result.

Select a single row to see the image preview. **Original**, **AI-generated** and **Compare** become available when the respective files can be loaded. The comparison view needs both previews. Double-click an image to open it in the default editor. Right-click a visible image in Processing or History to open it in the editor or select its file in File Explorer. In Compare, the right-click targets the image under the pointer, not the divider. Use the row context menu to open recorded images or the conversation, show the source or selected downloaded image in File Explorer, or copy selected rows as CSV. With the History grid focused, type a letter or digit to select the next matching filename (case-insensitive, wrapping at the end of the displayed order). Press **Home** or **End** to select the first or last displayed row. Sort by **Index** to inspect the one-based order of records in the saved history; sorting another column does not renumber the records.

Select rows to use **Requeue selected**, **Mark completed** or **Mark rejected** from the History toolbar or row context menu. Press **Delete** or use **Delete selected history records** to remove the selected records after confirmation. Only history records are removed; original, archived and downloaded image files are kept, and a backup is created. Sort by **Original path** to select records from an unwanted source folder. Deleted records are not restored by Start queue or by restarting WCIP. Files still in the configured source collection can be rediscovered only by explicitly clicking Scan folder. During queue processing, selecting the currently reserved image disables all four mutation actions for the entire selection. Other changes are saved and reflected in the grid immediately after confirmation and persistence, without waiting for generation to finish. Further edits are unavailable only while a manual save is in progress. Images marked completed or rejected or deleted before their turn are skipped; requeued records not already admitted to the current queue are picked up the next time it starts. Manual status changes do not generate or download images. Requeued originals that were previously moved are processed from their recorded archive path, even when subdirectory scanning is disabled. Their original paths must belong to the configured source collection. They retain their Windows natural position in the queue, are fingerprint-verified, and are not moved again. Missing, inaccessible or changed archived originals remain in history and are reported in the activity log. **Reset database…** backs up and resets the current provider's history after confirmation; it does not delete the source images, generated files, settings or Chrome profile. The queue remains empty until you explicitly click Scan folder to discover images again.

| Status | Meaning |
| :--- | :--- |
| Pending | Eligible for queue processing. |
| Sending / Submitted | Submission or response monitoring is in progress. |
| Generated | A result exists but automatic download or final completion has not occurred. |
| Completed | The job is complete (including manually completed records). |
| Rejected | The provider declined the request, or a completed response did not contain a recognized image. |
| Failed | A processing error occurred or the retry budget was exhausted. |
| QuotaExceeded | The service reported a usage limit. |
| MovePending | A generated image was saved; moving the original remains outstanding. |

## Errors and limits

By default, **Start queue** skips previously failed jobs in both modes. Use **Requeue selected** or enable **Retry failed jobs on queue start** under Settings > Queue to include them. Interrupted sequences requiring review still need explicit requeue. **Maximum rejects per conversation** (default 1; 0 disables the limit) starts the next image in a fresh conversation after the configured count of final rejected jobs without resending the rejected image. Sequential mode already starts a fresh conversation per original.

Recognized temporary response errors and response timeouts may consume the configured retry budget. Other failures, including ambiguous message identity or a failed download, can stop the queue. A configured rejection follow-up is a distinct optional operation; it is not governed by the temporary-error retry limit. Provider content decisions and usage limits remain in force.

See [Settings Reference](Settings.md) for the controls governing these operations and [Supported Providers](Providers.md) for provider-specific behavior.
