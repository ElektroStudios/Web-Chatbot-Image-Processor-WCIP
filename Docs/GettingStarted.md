# Getting Started

[Back to README](../README.md) · [User Guide](UserGuide.md) · [Settings Reference](Settings.md)

## Requirements

- Windows 10 or 11 (x64).
- [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0).
- Google Chrome (an installed or compatible portable installation) and access to a supported chatbot.
- An image collection that you are authorized to upload and process.

WCIP uses the selected chatbot's website and your existing account. It does not require a local AI model. The provider's availability, image-generation features, usage limits and terms still apply.

## Installation

1. Open the repository's [Releases page](https://github.com/ElektroStudios/Web-Chatbot-Image-Processor-WCIP/releases/latest) and download an available Windows x64 release. If using a ZIP, extract the entire archive to a writable folder; do not run the executable from inside the archive.
2. Install the .NET Desktop Runtime if necessary.
3. Run `WebChatbotImageProcessor.exe`. Keep the accompanying files, including `.playwright` and `Prompt.txt`, with the application.
4. If Chrome is not detected, select the executable in the **Chrome executable** field using **Browse…**.

## Configure a chatbot

1. In **Processing**, click **Change mode** in the chatbot button and choose ChatGPT, Gemini, Grok or Meta AI.
2. Click **Sign in (normal Chrome)**, sign in to the selected service, and complete any required account verification in Chrome. Configure the language as described below, then close the sign-in browser when finished.
3. Click **Open Chrome** to verify that the selected chatbot opens with your signed-in account. Do not start a second Chrome session using WCIP's dedicated profile while it is in use.

The account session, settings and history are separate for each provider. Switching providers does not copy your previous provider's settings.

## Language setup

> [!IMPORTANT]
> WCIP's built-in web selectors and response-recognition patterns target English and Spanish. These are intended automation languages, not a guarantee that every wording variant or website update is supported. Other languages may need additional calibration or source changes.

For the recommended English setup, use the Chrome window opened by **Sign in (normal Chrome)** for the selected provider:

1. Open `chrome://settings/languages` in that window. Under **Preferred languages**, add English if necessary and move it to the top of the list.
2. On Windows, you may also select **Display Google Chrome in this language** and relaunch Chrome if prompted. Changing Chrome's menus is optional; the preferred website language is more relevant to WCIP.
3. In the chatbot's own account or website settings, select English where a language option is available. If it is unavailable, check the actual interface after changing Chrome's preferred languages. The service may use its own saved language preference.
4. Avoid automatic page translation on the chatbot website; translated control names or page changes can interfere with selectors. Check the service's original interface instead.
5. Close the sign-in session, then use **Open Chrome** to check that the service displays the intended language. Repeat this setup for each provider you use, as WCIP maintains separate Chrome profiles.

Spanish is also a supported target. Use Spanish instead of English consistently if preferred. Neither configuration requires changing the Windows display language or regional number formats. See [Google Chrome Help](https://support.google.com/chrome/answer/173424?hl=en) for browser language settings.

**Interface language and response language are different.** The chatbot may reply in the language of your prompt even when its menus are in English. When practical, write the prompt in English or Spanish, or ask for textual replies in one of those languages. This does not guarantee that all service-generated notices will use that language.

- **Controls:** localized button names, menu labels and accessibility names can affect selectors. Many stable DOM attributes work across languages.
- **Responses and notices:** WCIP uses built-in regular expressions to recognize quota notifications, temporary errors and refusals. Unrecognized wording can lead to incorrect classification, missed quota detection or a timeout. These patterns are not editable in the Settings PropertyGrid.

For another language, consult the [Codegen Guide](Codegen.md) for selector calibration and [Troubleshooting](Troubleshooting.md) for reporting unrecognized responses. Test a small batch before relying on unattended processing.

## Run your first batch

1. Choose a **Source folder**. Enable **Include subfolders** if needed.
2. Choose an **Output folder** and enable **Automatically download generated AI images** if you want WCIP to save generated images.
3. Enter your image-editing instructions in **Prompt sequence**, with the first prompt selected. For chained edits, click **Add** and configure each additional prompt. Start with a small test collection and requests supported by the selected service. See [Prompt sequences](UserGuide.md#prompt-sequences).
4. Leave **Move source images after successful download** disabled until you are satisfied with the output. If enabled, configure a separate archive folder first.
5. Click **Scan folder** to discover and register images in History. Review the records and remove or mark any you do not want to process. Repeat this step only when you want to discover new or changed files. **Start queue** never scans automatically.
6. Click **Start queue** and monitor the **Activity Log**. Use **Stop** to request cancellation; an operation already in progress may need time to finish.
7. Open **History**, select a single record, and inspect its original and generated preview when available. Use **Open downloads** to access the output directory.

For selector or website problems, see [Playwright Codegen Guide](Codegen.md) and [Troubleshooting](Troubleshooting.md).
