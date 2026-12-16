# Web Chatbot Image Processor (WCIP) — Source code

## Build

Open `WebChatbotImageProcessor.sln` in Visual Studio with the .NET desktop development workload, or run these commands from `Source`:

```powershell
dotnet restore .\WebChatbotImageProcessor.sln
dotnet build .\WebChatbotImageProcessor.sln -c Release --no-restore
```

The application targets `net8.0-windows` and Windows x64, with Microsoft.Playwright 1.66.0 and System.IO.Hashing 8.0.0. A framework-dependent distribution requires the .NET 8 Desktop Runtime x64. Keep the published `.playwright` driver directory and `Prompt.txt` next to the executable. WCIP uses the configured installation of Chrome; no browser download is required for normal operation.

## Usage

1. Select the chatbot mode. Each mode has separate settings, history and a dedicated Chrome profile.
2. Select the source, download and optional processed-originals folders. Drag a single folder onto a folder field or a single Chrome executable onto the Chrome field. The download folder must be outside the source tree.
3. Sign in normally using **Sign in (normal Chrome)**, then close that browser. Configure selectors with **Codegen** and Settings where necessary. Codegen does not change settings automatically.
4. **Scan folder** discovers images and updates history without submitting a request. It is optional. **Start queue** saves settings, validates them, scans the current source folder and processes pending jobs. **Stop** cancels a scan or queue; an already submitted request can still finish on the website.
5. **History** supports natural sorting, image previews, conversation links, manual status updates and **Reset database**. Choose **Original**, **AI-generated**, or **Compare** beneath the image preview. When both files are available, Compare reveals the original on the left and the recorded download on the right, with a draggable divider initially centered. Double-click a visible image to open its actual file in the registered editor. The Processing preview context menu opens the captured original or navigates to its History row even if the queue advances. In History, **Copy selected rows as CSV** copies the selected rows and visible column headings in display order. Missing images disable their corresponding view. Reset affects only the selected provider, creates a backup and does not change source or downloaded files, settings or Chrome profiles. Previously processed source images can be discovered again. A cancelled scan does not publish partially discovered history.
6. Use **Hide setup** / **Show setup** to change the workspace layout. The accelerator is Alt+P.
7. Clear **Auto-scroll** beside **Clear log** to read earlier activity without new messages moving the viewport. The checkbox can be changed while processing; enabling it returns to the latest message.
8. Under **Settings → Browser**, **Auto-scroll after submission** enables a one-shot scroll to the end of the conversation after **Post-submit scroll delay (ms)** (default: 3000). It runs on the next response-monitor poll when the conversation viewport is available; it does not activate Chrome, send keyboard input or add a fixed wait to the queue. These preferences are saved separately for each provider.

9. The default **Response Timeout (seconds)** is 300. Response timeouts and recognized temporary chatbot errors (including the specific content-access and language-model capability failures) record the job as Failed and share the **Maximum temporary error retries** limit (default 2 retries after the initial attempt). Each retry starts a fresh conversation. Once the shared limit is exhausted, the queue advances and the next image receives its own retry budget. A failed follow-up is not resubmitted as a new original request. Quota handling is independent. Existing saved timeout values are preserved. Other ambiguous browser or download failures retain their existing handling.

## Local data

`%LOCALAPPDATA%\WebChatbotImageProcessor` contains `provider.json`, the activity log and the `Gemini` / `ChatGPT` subdirectories. Each provider has `settings.json`, `history.json`, `ChromeProfile` and optional history backups under `backups`. Keep a backup before manually moving or editing local data. The application preserves compatible older data and verifies legacy SHA-256 fingerprints before replacing them with XXH3-128 fingerprints. Unchanged files retain their recorded states. New files are hashed with XXH3-128 only.

## Test and publish

The solution includes one xUnit v3 regression project under `WebChatbotImageProcessor.Tests/`. It uses isolated temporary files and does not require a signed-in browser. Run it after building:

```powershell
dotnet test .\WebChatbotImageProcessor.Tests\WebChatbotImageProcessor.Tests.vbproj -c Release --no-build
```

Publish the application, not the test outputs:

```powershell
dotnet publish .\WebChatbotImageProcessor -c Release -r win-x64 --self-contained false -o .\publish
```

Use the chatbot services in accordance with their terms. Live browser behavior requires separate manual integration checks; local regression checks do not prove authenticated web compatibility.
