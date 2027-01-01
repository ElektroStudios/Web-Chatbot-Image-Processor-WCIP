# Playwright Codegen Guide

[Back to README](../README.md) · [Settings Reference](Settings.md) · [Troubleshooting](Troubleshooting.md)

## What Codegen does

WCIP integrates the Playwright Inspector so that you can record browser interactions and identify controls when a chatbot changes its website. **Codegen does not change Settings, start the queue, or automatically convert recorded C# into WCIP automation.**

## Record an interaction

1. Stop the queue and select the affected provider. Sign in normally first if needed.
2. Click **Codegen…** in WCIP. Chrome, Playwright Inspector and the application's instruction dialog open.
3. Enable **Record** in Inspector. Open a new conversation and use the website's attachment menu to select a small test image that you are authorized to upload.
4. Record the upload control, prompt editor and Send button. If testing only the attachment workflow, do not send the prompt; remove the test attachment afterward.
5. If testing generation, submit a permitted image request, wait for the output and record the full-size download action. Use **Pick Locator** to inspect message containers, progress indicators and generated-image controls.
6. Copy the generated C# recording before clicking **Resume** in Inspector. Share the relevant recording with the developer if the workflow needs recalibration.
7. Click **Resume** to finish. Clear any unsent test text and attachments before starting the queue. Closing only the instructions dialog does not end the Inspector session.

## Identify reliable selectors

Prefer stable attributes and accessible roles over long chains of generated CSS classes or positional indexes. For example, a control recorded as `GetByTestId("composer-send-button")` can be represented as the CSS selector `[data-testid='composer-send-button']`. A localized control may require a Playwright role selector such as `role=button[name=/^(Send|Enviar)$/i]`. These are examples; inspect the actual provider before applying them. Record the actual interface language and verify both English and Spanish variants when contributing shared defaults; do not assume that a translated label is present in the DOM.

Open Chrome DevTools with **F12** or **Ctrl+Shift+I**, use the element picker (**Ctrl+Shift+C**) and choose **Copy → Copy outerHTML** for the relevant element. Include only the necessary element and nearby container. For problems with replies or downloads, capture both the user turn and the corresponding assistant turn, including message identity attributes, completion state and the download control. Distinguish the generated image from the original attachment and earlier responses.

Check the element in the state where WCIP needs it (empty composer, attached file, generating, completed, sidebar open/closed). Some websites hide controls until hover or switch to a modal sidebar in a narrow browser window. Some remove older messages from the DOM as the conversation grows; a visible element count alone does not establish message identity.

## Apply and verify changes

In the active provider's settings tab, edit only the relevant provider's selector properties and click **Save settings**. `(Not configured)` is the explicit marker for an unavailable optional selector. Do not replace required message identity controls with broad selectors just to make a run continue.

Codegen records web interactions, not the meaning of chatbot replies. For a new language, changing selectors may not be sufficient: unrecognized errors, quota notices or refusals can require updates to the built-in response classifier. Include the exact relevant message and its language in a report (redact private information). See [Language setup](GettingStarted.md#language-setup).

Test one or two permitted requests before running a large batch. If a changed DOM requires different navigation, identity tracking, attachment readiness or download behavior, selector changes alone may not be sufficient; report the recording and relevant HTML to the developer.

Never include cookies, authentication headers, session tokens or private account data in a recording or issue. See the [Playwright Inspector documentation](https://playwright.dev/dotnet/docs/debug) for more about locator inspection.
