# Frequently Asked Questions

[Back to README](../README.md) · [Getting Started](GettingStarted.md) · [User Guide](UserGuide.md)

### Does WCIP use an API or a local model?

No. It automates the supported chatbot websites through Chrome using Playwright. The selected service performs the generation remotely.

### Is a subscription required?

WCIP does not provide a chatbot subscription. Whether a free or paid account can generate images, and how many, depends on the provider and its current terms and limits.

### Does WCIP preserve my original images?

By default, the option to move originals is disabled. If you enable it, eligible originals are moved to the configured archive folder after successful download. Use a separate folder and test with copies before a large batch.

### Do I have to scan the folder before every queue run?

No. **Scan folder** discovers new or changed files and registers them in History. **Start queue** processes only eligible records already saved for the selected source folder and subfolder scope. Deleting a record keeps it out of subsequent queue runs, including after restarting WCIP. Explicitly scanning again can rediscover files still on disk.

### Why is my generated image not marked Completed?

With automatic downloads disabled, a generated result remains `Generated`. A successful download (and archive move when required) completes the normal workflow. Manual status changes are possible in History.

### Why are identical filenames or fingerprints shown separately?

History identifies an image using its path and content fingerprint, within a provider's history. Files in different directories can have identical contents and still be separate source records. Moving an original through WCIP records its archive path.

### Can I switch chatbots without losing my history?

Yes. Each provider has separate history, settings and a dedicated Chrome profile. Switching providers loads the corresponding data.

### Why did WCIP stop instead of continuing?

A missing or ambiguous control, changed message identity, failed submission/download or unresolved conversation recovery can stop the queue. Review the Activity Log and [Troubleshooting](Troubleshooting.md). Do not blindly requeue a request if the provider may already have accepted it.

### Do I need to use English or change Windows language?

No. WCIP targets English and Spanish chatbot interfaces and diagnostic messages. English is recommended for Chrome and the chatbot when setting up a new provider. Other languages may need selector or response-classifier changes; changing Windows is not required. See [Language setup](GettingStarted.md#language-setup).

### Can Codegen fix selectors automatically?

No. It records actions and helps identify elements. Edit the appropriate selector in Settings or report a workflow change to the developer. See the [Codegen Guide](Codegen.md).

### How do I back up or reset my history?

Use the application's **Data folder** button to locate data. Back up settings/history while the application is closed. **Reset database…** creates a history backup and resets only the active provider's history after confirmation; it does not reset browser profiles or delete images.
