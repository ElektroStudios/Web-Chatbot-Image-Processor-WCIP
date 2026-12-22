# Supported Providers

[Back to README](../README.md) · [Getting Started](GettingStarted.md) · [Playwright Codegen Guide](Codegen.md)

All four providers use Chrome and support automated queues in the current source. WCIP uses the website, not a local model or the provider's API. Access, image-generation capabilities, service rules and quotas depend on your account and the selected service.

| Provider | Website | Default output folder (under Pictures) | Workflow |
| :--- | :--- | :--- | :--- |
| ChatGPT | [chatgpt.com](https://chatgpt.com/) | `ChatGPT Generated Images` | Dedicated ChatGPT workflow, with message identity tracking and image choice handling. |
| Gemini | [gemini.google.com](https://gemini.google.com/app) | `Generated AI Images` | Dedicated Gemini workflow, including direct or menu-based full-size download routes. |
| Grok | [grok.com](https://grok.com/) | `Grok Generated Images` | Shared direct-image workflow with Grok-specific DOM attributes and selectors. |
| Meta AI | [meta.ai](https://www.meta.ai/) | `Meta AI Generated Images` | Shared direct-image workflow with Meta AI-specific selectors, draft verification and conversation recovery. |

## Language compatibility

All providers target English and Spanish for localized controls and diagnostic text. The actual interface can depend on Chrome preferences, account settings and service behavior. Prefer English for initial setup and troubleshooting; other languages may need selector calibration and response-classifier changes. See [Language setup](GettingStarted.md#language-setup).

## Gemini and ChatGPT

Their browser workflows include provider-specific selectors and logic. Optional selectors for image modes, choice controls or download dialogs are meaningful only when the corresponding workflow supports them. Do not copy one provider's selector values into another provider's settings.

## Grok and Meta AI

These providers share direct-image monitoring and download code, but each has its own selector profile. WCIP verifies the user and assistant message identities, completed response and image/download controls before associating the result with a job. Ambiguous identities or unavailable controls may stop the queue rather than selecting a different image.

Grok virtualizes complete message wrappers (`response-*`), including both user messages and assistant responses at either end of the viewport. WCIP retains the ordered logical history independently of the mounted DOM and validates both roles together. Previously confirmed identities may disappear and reappear, but unknown, duplicate or reordered turns are not accepted as prior history. The conversation path and a surviving known turn establish continuity; the new user/assistant pair must be uniquely identified and mounted before its result is confirmed. If the new turn or conversation continuity remains unverified until the timeout, WCIP stops for review instead of automatically resending that request. Downloads still require the confirmed response and its own image and download control. Meta AI retains its separate strict mounted-message validation.

Meta AI also verifies multiline drafts and can recover a submitted conversation that remains in history while the main view returns to the home page. Recovery relies on a comparable history snapshot and verifies the recovered prompt and attachment before proceeding; it does not resend a request during recovery. If verification fails, the queue can stop. On narrow windows WCIP dismisses the responsive history drawer before composer interactions.

The newer provider integrations may need calibration as their websites evolve. See [Codegen](Codegen.md) if a control changes.

## Provider-local data

Each provider has a dedicated subdirectory under `%LOCALAPPDATA%\WebChatbotImageProcessor` (`Gemini`, `ChatGPT`, `Grok`, `MetaAI`). Each contains `settings.json`, `history.json` and a `ChromeProfile` directory as needed. The activity log and provider selection are stored at the application data root. Use **Data folder** in Settings to access the application's data. Protect Chrome profiles because they may contain authenticated sessions.
