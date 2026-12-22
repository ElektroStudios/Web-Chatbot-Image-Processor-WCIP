# Troubleshooting

[Back to README](../README.md) · [Getting Started](GettingStarted.md) · [Codegen](Codegen.md)

| Symptom | What to check |
| :--- | :--- |
| Chrome cannot start | Verify the configured Chrome executable, Windows x64 runtime, and that no other process is using the dedicated profile. |
| The chatbot asks you to sign in or verify your account | Close the automated browser and use **Sign in (normal Chrome)**. Complete verification yourself; if the service does not allow access, stop and consult the provider. |
| A selector times out or cannot find a control | Inspect the actual page using **Codegen…**. Check the provider, localization, current page and whether a dialog obscures the control. |
| A quota, error or refusal message is not recognized correctly | Check the language of the actual message, not just the website menus. Try a supported language for future requests and report the exact diagnostic text and provider if it remains unrecognized. Selector calibration alone cannot change response classification. See [Language setup](GettingStarted.md#language-setup). |
| Attachment preview cannot be verified | Check the original file, supported format, the actual attachment preview selector and upload/preview timeouts. Do not assume a submission occurred. |
| Response times out | Check whether the service is still generating, the response timeout, completion selectors and progress indicators. Temporary failures may consume the retry budget. |
| Message identities changed or older messages are no longer mounted | Review the conversation; a fresh conversation or updated workflow may be necessary. Grok tolerates virtualized confirmed turns, but stops when conversation continuity, identity order or the expected response cannot be verified. Avoid manual interaction in an active automated session. |
| Meta AI remains on the home page after sending | WCIP attempts verified history recovery when a comparable baseline is available. If recovery fails, inspect the provider's history before manually requeuing; a result may already exist. |
| Meta AI's sidebar covers the composer | The responsive mobile drawer is dismissed by WCIP when possible. If it cannot close, close it manually before continuing and report the log if the problem recurs. |
| Download fails | Verify the output directory, permissions, available disk space and the response-local download control. Check the conversation before requeuing. |
| Only Original is enabled in History | Check that the recorded downloaded file exists and is readable. Compare requires both previews. WebP is decoded separately using SkiaSharp; a missing or invalid image still cannot be previewed. |
| Quota exceeded | Respect the provider's limits. WCIP waits according to the configured quota interval; it cannot change the actual limit or reset time. |
| Previously processed files reappear | Check the active provider, path, content fingerprint and history. Identical bytes at different source paths can be separate records. |

## Reporting a problem

Include the WCIP version, selected provider, Windows/Chrome version, interface language, relevant Activity Log lines, the observed behavior and what you expected. For website changes, include a minimal Codegen recording or relevant DOM attributes as described in the [Codegen Guide](Codegen.md).

Before sharing logs or screenshots, redact personal paths, prompts, account information and any authentication data. Never share the Chrome profile itself. Review existing [issues](https://github.com/ElektroStudios/Web-Chatbot-Image-Processor-WCIP/issues) before opening a new report.
