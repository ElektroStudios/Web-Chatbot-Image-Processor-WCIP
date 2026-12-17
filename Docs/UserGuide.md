# User Guide

[Back to README](../README.md) · [Getting Started](GettingStarted.md) · [Settings Reference](Settings.md)

## Processing tab

| Control | Purpose |
| :--- | :--- |
| Change mode | Select a chatbot and load its own settings and history. |
| Source folder / Include subfolders | Select the input directory and whether to scan nested directories. |
| Output folder / Open downloads | Select and open the destination for generated images. |
| Prompt template | Enter the instructions submitted with each source image. |
| Automatically download generated AI images | Save a verified generated image to disk. |
| Prevent system sleep | Keep Windows awake while the queue is active, including quota waits. |
| Move source images after successful download | Archive eligible originals after their output has been saved successfully. |
| Scan folder | Discover images without submitting requests. |
| Start queue / Stop | Start batch processing or request cancellation. |
| Sign in (normal Chrome) / Open Chrome / Close Chrome | Manage the provider's dedicated Chrome session. |
| Codegen… | Open the Playwright Inspector for recording and inspecting controls. |

You can drag a single folder onto a directory field or a single Chrome executable onto its path field. The scanner recognizes JPG/JPEG, PNG, WebP, BMP, GIF, AVIF, HEIC and HEIF; actual upload and preview support depend on the provider and image decoder.

## Processing workflow

WCIP scans the source folder and compares discovered paths and content fingerprints with the provider's persistent history. It submits pending requests in sequence, verifies the corresponding response, and optionally downloads the result. A new conversation is opened when the configured image request limit is reached.

Enable **Prevent system sleep** before starting an unattended queue if you want to avoid automatic Windows sleep. The display may still turn off. The request is released when the queue ends or stops; it does not block manual sleep, shutdown, restart or enforced power events.

Keep the browser available during processing. Avoid manual edits, navigation or simultaneous submissions in the automated session: they can invalidate the association between the original image, its message and the generated result.

## History tab

The history records the source path, filename, content fingerprint, status, submission attempts, timestamp, diagnostic details, conversation URL and downloaded path. A recorded archive path is used when the original has been moved.

Select a single row to see the image preview. **Original**, **AI-generated** and **Compare** become available when the respective files can be loaded. The comparison view needs both previews. Double-click an image to open it in the default editor. Use the context menu to open recorded images or the conversation, or copy selected rows as CSV.

When processing is idle, select rows to use **Requeue selected**, **Mark completed** or **Mark rejected**. Manual status changes do not generate or download images. Requeued originals that were previously moved are processed from their recorded archive path, even when subdirectory scanning is disabled. Their original paths must belong to the configured source collection. They retain their Windows natural position in the queue, are fingerprint-verified, and are not moved again. Missing, inaccessible or changed archived originals remain in history and are reported in the activity log. **Reset database…** backs up and resets the current provider's history after confirmation; it does not delete the source images, generated files, settings or Chrome profile. Previously processed source images can be discovered again.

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

Recognized temporary response errors and response timeouts may consume the configured retry budget. Other failures, including ambiguous message identity or a failed download, can stop the queue. A configured rejection follow-up is a distinct optional operation; it is not governed by the temporary-error retry limit. Provider content decisions and usage limits remain in force.

See [Settings Reference](Settings.md) for the controls governing these operations and [Supported Providers](Providers.md) for provider-specific behavior.
