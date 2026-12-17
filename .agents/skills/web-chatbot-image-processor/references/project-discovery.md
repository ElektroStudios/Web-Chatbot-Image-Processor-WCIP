# WCIP project discovery

| Location | Responsibility |
|---|---|
| `Source/WebChatbotImageProcessor.sln` | Solution with the application and one regression project. |
| `Source/WebChatbotImageProcessor/` | VB.NET .NET 8 Windows Forms application, Windows x64. |
| `UI/` | Forms, layout, provider UI, history previews, display formatting and themed controls. |
| `Configuration/` | Shared AppSettings, ProviderSelectorSettings engine, selector conversion and prompt sequence settings. |
| `Processing/` | Prompt sequence download and retry policy. |
| `Providers/` | Provider catalog, metadata, workflow identifiers and matching `AppSettings.<Provider>.vb` files for all four providers; shared direct-image workflow and internal DOM contracts in `Providers/DirectImage/` and provider folders. |
| `Browser/` | Shared Playwright client, Chrome discovery and response classification. |
| `History/` | Image jobs, job status, per-prompt results, history store and fingerprints. |
| `Persistence/` | JSON storage, provider-specific data paths and compatible data migration. |
| `Files/`, `Diagnostics/` | File moves, natural ordering and activity logging. |
| `Source/WebChatbotImageProcessor.Tests/` | Unified xUnit v3 regression project referencing the application. |
| `appveyor.yml` | Windows build, tests, framework-dependent x64 ZIP. |
| `.github/workflows/build.yml` | Build/test and SonarQube Cloud analysis. |
| `.agents/skills/web-chatbot-image-processor/`, `.claude/skills/web-chatbot-image-processor/` | Identical project skill copies; keep synchronized when editing. |
| `Docs/CHANGELOG.md`, `README.md` | Public release information. |

Before edits, inspect the actual working tree, project files, version metadata, CI and relevant tests. The repository slug is `ElektroStudios/Web-Chatbot-Image-Processor-WCIP`; Sonar project key is `ElektroStudios_Web-Chatbot-Image-Processor-WCIP`, organization `elektrostudios`. The product/executable names are `Web Chatbot Image Processor (WCIP)` and `WebChatbotImageProcessor.exe`. Keep root CLAUDE.md unchanged unless explicitly requested. Do not include generated build output, profiles, history, credentials, IDE caches or user settings in source archives.
