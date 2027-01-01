# Settings Reference

[Back to README](../README.md) · [User Guide](UserGuide.md) · [Playwright Codegen Guide](Codegen.md)

The settings tab displays the active provider name (for example, **ChatGPT settings** or **Gemini settings**). Settings are saved separately for each provider. The values below are the defaults in the current source, not a guarantee of how long a particular service will take to respond. Existing saved settings may differ. Use **Save settings** to persist edits and **Restore defaults** to restore editable property-grid defaults for the selected provider.

## Processing options

These options are configured on the **Processing** tab rather than in the property grid.

| Option | Default / purpose |
| :--- | :--- |
| Source folder | `Pictures\Source Images`; choose your own input folder. |
| Output folder | Provider-specific directory under Pictures; see [Supported Providers](Providers.md). |
| Include subfolders | Off; enable to discover nested source directories and admit their existing history records when starting the queue. |
| Chrome executable | Configured path; Chrome discovery checks supported installations if the configured path cannot be resolved. |
| Prompt sequence | A provider-local ordered list. Uncheck **Enable sequential prompting** to run only the first prompt without deleting the other steps. A single active step retains the previous prompt behavior. |
| Attach original image | Mandatory for step 1; optional for later steps. Off sends text only in the same conversation. |
| Download intermediate images | On; when automatic downloads are enabled, save every successful stage. Off saves only the last stage. |
| Automatically download generated AI images | Off; save the confirmed result when enabled. |
| Prevent system sleep | Off; request that Windows prevent idle sleep while the queue runs, including quota waits. Does not keep the display on or prevent manual shutdown. |
| Move on success | Off; move source images after a successful download. Select an archive destination before enabling it. |
| Rejection follow-up | Off for new steps; each prompt has its own optional single eligible follow-up. |
| Reattach the original image to the follow-up message | Off; controls whether the optional follow-up includes the original file. |

## Retry and quota semantics

`MaxTemporaryRetries` is the maximum number of additional attempts after recognized temporary response errors and recoverable response timeouts (the initial attempt is not included). A value of `0` disables these retries. With a budget of two, an eligible failure can be retried at most twice in new conversations. Exhausted jobs remain `Failed` and the queue advances. Failures for which no recovery is defined may stop the queue instead.

The optional rejection follow-up is separate: each prompt uses its own configured follow-up text once in the same conversation, subject to the existing eligibility checks. For example, a text-only follow-up is skipped when the response indicates that the image cannot be accessed. The original-request retry budget is not used after a follow-up has been attempted. Neither feature changes the provider's content decisions.

For multiple prompts, the first confirmed temporary-error response can use the existing retry budget in a fresh conversation. Later failures and ambiguous timeouts do not automatically replay the sequence or transfer its dependent steps to another chat. Review interrupted jobs before explicitly requeueing them. See [Prompt sequences](UserGuide.md#prompt-sequences).

The rejected-image limit counts final rejected jobs, not each response or follow-up. It resets when a fresh conversation starts and never resends a rejected job. Previously failed jobs remain in History until explicitly requeued or admitted using **Retry failed jobs on queue start**.

Quota handling uses a separate interval. This is the application's wait duration, not a prediction of the service's reset time. Unverified submissions may stop rather than be repeated. Respect the provider's usage limits.

## Queue settings

| Property-grid name | Default | Description |
| :--- | ---: | :--- |
| Image requests per conversation | 20 | Maximum image requests per conversation (1–100). Single-prompt processing starts a new conversation at this limit; multi-prompt processing requires all normal steps to fit the limit and isolates each original in its own conversation. |
| Maximum rejects per conversation | 1 | Number of finally rejected images per conversation (0–100). When reached, the next image starts a new conversation; zero disables this limit. Multi-prompt jobs already use a new conversation per source. |
| Retry failed jobs on queue start | False | Include previously failed jobs at Start queue in either mode. Off requires explicit requeue; interrupted sequences marked for review always require explicit requeue. Does not affect retries during an active image. |
| Response Timeout (seconds) | 300 | Maximum waiting time for one response, in seconds. |
| Delay between requests (ms) | 1,000 | Delay after a finished request before the next image or retry. Milliseconds. |
| Quota retry interval (minutes) | 60 | Time to wait before retrying after image quota exhaustion. Minutes (1-1440). |
| Maximum temporary error retries | 2 | Shared retry limit per image for temporary chatbot errors, recognized capability failures and response timeouts. Zero disables these retries; exhausted jobs remain Failed and the queue advances. |

## Browser settings

| Property-grid name | Default | Description |
| :--- | ---: | :--- |
| Auto-scroll after submission | True | Scroll the conversation to the bottom after submitting a prompt, without activating Chrome or sending keyboard input. |
| Post-submit scroll delay (ms) | 3,000 | Minimum delay after submitting a prompt before scrolling the conversation to the bottom (ms). Applied on the next response-monitor poll. |

## Timing settings

| Property-grid name | Default | Description |
| :--- | ---: | :--- |
| Browser Startup Timeout (seconds) | 30 | Maximum time to launch Chrome. Seconds. |
| Action Timeout (seconds) | 15 | Maximum time for standard web control actions and navigation, including ChatGPT composer readiness checks. Seconds. |
| Window Check Timeout (seconds) | 5 | Maximum time for a Chrome window state command. Seconds. |
| New Conversation Timeout (seconds) | 60 | Maximum time to confirm an empty new conversation (ChatGPT also waits for its composer to become ready). Seconds. |
| Upload Menu Timeout (seconds) | 10 | Maximum time per attempt to find the upload action. Seconds. |
| File Chooser Timeout (seconds) | 20 | Maximum time for the file chooser to open. Seconds. |
| File Upload Timeout (seconds) | 30 | Maximum time for Playwright to attach the local file. Seconds. |
| Attachment Preview Timeout (seconds) | 30 | Maximum time for the attachment preview to become ready (ChatGPT also waits for processing to finish). Seconds. |
| Send Enabled Timeout (seconds) | 30 | Maximum time for the Send button to become enabled (ChatGPT also rechecks attachment readiness). Seconds. |
| Download Button Timeout (seconds) | 20 | Maximum time to locate the full-size download button. Seconds. |
| Download Start Timeout (seconds) | 120 | Maximum time for the download event to begin. Seconds. |
| Download Save Timeout (seconds) | 180 | Maximum time to save the downloaded bytes. Seconds. |
| Menu Diagnostic Timeout (seconds) | 1 | Maximum time for reading a diagnostic menu item. Seconds. |
| Response Poll (ms) | 2,000 | Delay between checks for a response. Milliseconds. |
| Conversation Poll (ms) | 250 | Delay between checks for an empty conversation. Milliseconds. |
| Upload Menu Poll (ms) | 200 | Delay between checks for the upload action and the attachment preview. Milliseconds. |
| Window Restore Delay (ms) | 500 | Settling time after restoring a minimized Chrome window. Milliseconds. |
| Response Stable Samples | 3 | Consecutive identical response observations before classifying a result. |
| Download Grace Samples | 8 | Consecutive observations allowed for an image download control to appear. |
| Upload Menu Attempts | 2 | Maximum attempts to open the upload menu before stopping. |

## Preview settings

| Property-grid name | Default | Description |
| :--- | ---: | :--- |
| Preview Debounce (ms) | 180 | Delay before refreshing the preview after a resize. Milliseconds. |

## Valid ranges

- Image requests per conversation: 1–100.
- Maximum temporary error retries and maximum rejects per conversation: 0–100.
- Quota retry interval: 1–1,440 minutes.
- Timeout properties expressed in seconds: 1–3,600.
- Millisecond properties: 1–600,000, except inter-request delay, window restore delay and post-submit scroll delay, which can also be zero.
- Stable/grace sample counts and upload menu attempts: 1–100. Download grace samples must be at least response stable samples.

## Selectors

Selectors identify elements in the provider's website. The property names below are shared, but their values and availability are provider-specific. Required selectors must be configured; optional ones may use `(Not configured)`. Consult [Codegen](Codegen.md) before changing any value. Localized selector values can be edited here; the regular expressions that classify chatbot replies and quota/error notifications are part of the application code, not PropertyGrid settings. See [Language setup](GettingStarted.md#language-setup).

| Property-grid name | Purpose |
| :--- | :--- |
| New conversation selector | Fallback new conversation control used when direct navigation fails. |
| Sidebar menu selector | Fallback control used to open the sidebar when necessary. |
| Direct file input selector | Optional unique input[type=file] for direct attachment; if not configured, use the captured file chooser via the upload menu. |
| Image creation mode selector | Optional control to enable the image creation tool after opening a new chat. Use only a verified selector. |
| Prompt editor selector | Unique visible prompt editor. |
| Attachment menu selector | Attachment menu button (recorded: Subidas y herramientas). |
| Upload action selector | File upload menu action (recorded: Archivos. Documentos, datos,). |
| Attachment preview selector | Visible attachment confirmation control. ChatGPT also checks attachment evidence inside the prompt composer. No request is sent without confirmation. |
| User message selector | Each submitted user turn, not the composer. ChatGPT: supplementary check; the new assistant response is tracked by its own key. |
| Chatbot response selector | One container per assistant response. ChatGPT requires the container to carry data-turn-key for safe response identity tracking. |
| Generating indicator selector | Visible control indicating generation is still underway. |
| Response completion selector | Relative to a single assistant response. ChatGPT: completed turn marker. Gemini: existing completion control, never clicked. |
| Generated image selector | Relative to the latest response. A generated image or its image container; used to reveal download controls. |
| Generated image download control | Relative to the latest response. Gemini: full-size download button. ChatGPT: opens the generated image's share/download dialog. |
| Image download dialog selector | ChatGPT only: visible dialog opened by the generated image's share control. |
| Dialog download button selector | ChatGPT only: download button inside the generated image dialog. |
| Dialog close button selector | ChatGPT only: closes the generated image dialog after downloading. |
| Share scope: this image selector | ChatGPT only: option shown after the share control when the response has several images (This image / All images of the series). Used when downloading one image or as a fallback if the series option is unavailable. Not configured = do nothing. |
| Share scope: all images in series selector | ChatGPT only: option for downloading all generated images in the current series. |
| Image choice (first image) selector | ChatGPT only: button that picks the first image when ChatGPT offers two images to choose from (Which image do you like more?). The app waits for a complete response and confirms the preference before downloading. Not configured = do nothing. |
| Notification selector | Visible live notifications, not the conversation body. |

The provider's stock selectors are defined in the corresponding source files described in [Source Code Organization](Architecture.md). All four `AppSettings.<Provider>.vb` files use the common selector configuration engine. Missing JSON properties inherit only the selected provider’s defaults; exact legacy stock values are migrated without replacing arbitrary calibrated values. Do not copy all selectors between providers.
