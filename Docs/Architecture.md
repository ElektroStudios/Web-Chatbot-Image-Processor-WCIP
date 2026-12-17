# Source Code Organization

[Back to README](../README.md) · [Supported Providers](Providers.md) · [Settings Reference](Settings.md)

The solution is `Source/WebChatbotImageProcessor.sln`. The application targets VB.NET / .NET 8 Windows Forms (Windows x64); the xUnit v3 regression project references the application. Physical folders do not change the existing VB root namespace or JSON property names.

| Application directory | Responsibility |
| :--- | :--- |
| `Browser/` | Shared `ChatbotWebClient`, result model, Chrome discovery and response classification. |
| `Configuration/` | Shared `AppSettings`, selector type converter, `PromptStep` and sequence compatibility helpers. |
| `Processing/` | Browser-independent prompt sequence decisions, including download and retry policies. |
| `Providers/` | Provider catalog, identifiers and individual provider folders. |
| `Providers/DirectImage/` | Shared direct-image workflow and profile implementation for Grok and Meta AI. |
| `History/` | `ImageJob`, `JobStatus`, `PromptStepResult`, history persistence coordination, discovery and fingerprints. |
| `Persistence/` | Provider-specific data paths, JSON read/write and data migration. |
| `Files/` | File moves and natural filename comparison. |
| `Diagnostics/` | Activity log writer. |
| `UI/` | Forms, designers, resources, provider UI and formatting. `Previews/` owns preview loading and `Theming/` holds reusable dark controls. |
| `Assets/` | Embedded provider logos. |

`Program.vb`, the project file, `Prompt.txt` and the executable icon remain at the application project root. Tests are grouped by their primary subsystem; the test project and shared `TestWorkspace.vb` stay at its root.

## Where provider settings live

`Configuration/AppSettings.vb` defines the persisted settings schema and common queue/timing properties. Selector properties start unconfigured; the selected provider supplies their stock values. `Configuration/ProviderSelectorSettings.vb` is the single engine for initializing and migrating selector values. The `ProviderCatalog` registers each provider's configuration contract, home URL, data directory, default output folder and independent browser workflow. `ProviderDefinition.vb` and `ProviderWorkflow.vb` contain the shared metadata types.

| Provider | Selector defaults and migrations | Browser workflow |
| :--- | :--- | :--- |
| ChatGPT | `Providers/ChatGPT/AppSettings.ChatGPT.vb` | `ChatbotWebClient.ChatGPT.vb` |
| Gemini | `Providers/Gemini/AppSettings.Gemini.vb` | `ChatbotWebClient.Gemini.vb` |
| Grok | `Providers/Grok/AppSettings.Grok.vb` | `Providers/DirectImage/ChatbotWebClient.DirectImage.vb` |
| Meta AI | `Providers/MetaAI/AppSettings.MetaAI.vb` | Shared direct-image workflow and `Providers/MetaAI/ChatbotWebClient.MetaAI.vb` |

All four provider-specific `AppSettings` partial files define a stock selector dictionary and a dictionary of exact legacy values. The common engine applies these definitions; it does not switch on provider or browser workflow. Each `DirectImageProfile.<Provider>.vb` now contains only internal DOM identity attributes and response body information for the shared direct-image workflow. It is not responsible for configurable selector defaults or migrations.

`AppSettings.Defaults(provider)` creates a fully initialized settings instance for that provider, including its default output directory. `JsonStore.ReadSettings` uses the same factory during deserialization: saved properties take precedence, while absent properties retain the selected provider's defaults rather than inheriting Gemini's selectors. The parameterless constructor remains Gemini-compatible for existing callers. The provider-local JSON paths and property names are unchanged. Existing custom selector values are preserved; recognized previous stock values are migrated. For compatibility, Gemini retains explicitly unconfigured stock selectors during migration, whereas the other three providers restore their stock values in that case. Restore defaults uses the same provider factory for the PropertyGrid.

## Prompt sequences

`PromptSequenceSettings` reads the provider-local `PromptSequence` collection or converts the legacy prompt and follow-up fields into the first step. Saving mirrors the first step into the legacy fields. `MainForm.PromptSequence.vb` handles the shared step selector and history output selection; `MainForm.SequenceProcessing.vb` coordinates stage execution through the existing provider client and persistent history. `PromptSequencePolicy` contains the pure download and retry decisions. The original single-prompt queue path remains in `MainForm.vb`.

Persist each attempted stage before sending and mark the job review-required until the sequence finishes with the requested downloads. Do not silently regenerate partial sequences after interruption; the existing browser baselines cannot be reconstructed from a URL alone. `ImageJob.Copy` owns independent copies of stage results for staged history writes.

## Build and tests

From the repository root, using a Windows x64 development environment with the .NET 8 SDK:

```powershell
dotnet restore Source/WebChatbotImageProcessor.sln
dotnet build Source/WebChatbotImageProcessor.sln -c Release --no-restore
dotnet test Source/WebChatbotImageProcessor.Tests/WebChatbotImageProcessor.Tests.vbproj -c Release --no-build
```

Keep provider-local profiles, settings and history compatible when editing workflows. Consult [AGENTS.md](../AGENTS.md) for repository engineering conventions. Do not include generated build output or private browser data in contributions.
