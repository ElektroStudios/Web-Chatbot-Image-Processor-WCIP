# Source Code Organization

[Back to README](../README.md) · [Supported Providers](Providers.md) · [Settings Reference](Settings.md)

The solution is `Source/WebChatbotImageProcessor.sln`. The application targets VB.NET / .NET 8 Windows Forms (Windows x64); the xUnit v3 regression project references the application. Physical folders do not change the existing VB root namespace or JSON property names.

| Application directory | Responsibility |
| :--- | :--- |
| `Browser/` | Shared `ChatbotWebClient`, result model, Chrome discovery and response classification. |
| `Configuration/` | Shared `AppSettings` and selector type converter. |
| `Providers/` | Provider catalog, identifiers and individual provider folders. |
| `Providers/DirectImage/` | Shared direct-image workflow and profile implementation for Grok and Meta AI. |
| `History/` | `ImageJob`, `JobStatus`, history persistence coordination, discovery and fingerprints. |
| `Persistence/` | Provider-specific data paths, JSON read/write and data migration. |
| `Files/` | File moves and natural filename comparison. |
| `Diagnostics/` | Activity log writer. |
| `UI/` | Forms, designers, resources, provider UI and formatting. `Previews/` owns preview loading and `Theming/` holds reusable dark controls. |
| `Assets/` | Embedded provider logos. |

`Program.vb`, the project file, `Prompt.txt` and the executable icon remain at the application project root. Tests are grouped by their primary subsystem; the test project and shared `TestWorkspace.vb` stay at its root.

## Where provider settings live

`Configuration/AppSettings.vb` defines the persisted settings schema, common queue/timing properties, selector properties and their initial values (including the original Gemini defaults). `Providers/ProviderCatalog.vb` associates each provider with its home URL, data directory, default output folder and workflow.

| Provider | Selector defaults and migrations | Browser workflow |
| :--- | :--- | :--- |
| Gemini | `Providers/Gemini/AppSettings.Gemini.vb` (plus common initial values) | `ChatbotWebClient.Gemini.vb` |
| ChatGPT | `Providers/ChatGPT/AppSettings.ChatGPT.vb` | `ChatbotWebClient.ChatGPT.vb` |
| Grok | `Providers/Grok/DirectImageProfile.Grok.vb` | `Providers/DirectImage/ChatbotWebClient.DirectImage.vb` |
| Meta AI | `Providers/MetaAI/DirectImageProfile.MetaAI.vb` | Shared direct-image workflow and `Providers/MetaAI/ChatbotWebClient.MetaAI.vb` |

Grok and Meta AI do not need duplicate `AppSettings` classes. Their `DirectImageProfile` partial files contain distinct default selectors and DOM identity attributes; the common profile applies those defaults. The provider catalog directs configuration migration to the appropriate implementation. Non-Gemini defaults clear inherited selectors before applying the registered provider's values.

## Build and tests

From the repository root, using a Windows x64 development environment with the .NET 8 SDK:

```powershell
dotnet restore Source/WebChatbotImageProcessor.sln
dotnet build Source/WebChatbotImageProcessor.sln -c Release --no-restore
dotnet test Source/WebChatbotImageProcessor.Tests/WebChatbotImageProcessor.Tests.vbproj -c Release --no-build
```

Keep provider-local profiles, settings and history compatible when editing workflows. Consult [AGENTS.md](../AGENTS.md) for repository engineering conventions. Do not include generated build output or private browser data in contributions.
