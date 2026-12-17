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

1. In **Processing**, click **Change mode** in the chatbot button and choose Gemini, ChatGPT, Grok or Meta AI.
2. Click **Sign in (normal Chrome)**, sign in to the selected service, and complete any required account verification in Chrome. Close the sign-in browser when finished.
3. Click **Open Chrome** to verify that the selected chatbot opens with your signed-in account. Do not start a second Chrome session using WCIP's dedicated profile while it is in use.

The account session, settings and history are separate for each provider. Switching providers does not copy your previous provider's settings.

## Run your first batch

1. Choose a **Source folder**. Enable **Include subfolders** if needed.
2. Choose an **Output folder** and enable **Automatically download generated AI images** if you want WCIP to save generated images.
3. Enter your image-editing instructions in **Prompt template**. Start with a small test collection and a request supported by the selected service.
4. Leave **Move source images after successful download** disabled until you are satisfied with the output. If enabled, configure a separate archive folder first.
5. Optionally click **Scan folder** to discover files before sending anything. **Start queue** also scans automatically.
6. Click **Start queue** and monitor the **Activity Log**. Use **Stop** to request cancellation; an operation already in progress may need time to finish.
7. Open **History**, select a single record, and inspect its original and generated preview when available. Use **Open downloads** to access the output directory.

For selector or website problems, see [Playwright Codegen Guide](Codegen.md) and [Troubleshooting](Troubleshooting.md).
