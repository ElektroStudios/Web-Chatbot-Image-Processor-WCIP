# WCIP project discovery

| Location | Responsibility |
|---|---|
| `Source/WebChatbotImageProcessor.sln` | Solution with the application and one regression project. |
| `Source/WebChatbotImageProcessor/` | VB.NET .NET 8 Windows Forms application, Windows x64. |
| `MainForm.vb`, `MainForm.Designer.vb`, `MainForm.*.vb` | Queue, UI, layout, provider state, history previews and deferred tab focus. |
| `Models.vb`, `ProviderCatalog.vb`, `AppSettings.*.vb` | Provider registry, settings and selector migrations, ImageJob, HistoryStore, JSON persistence and fingerprints. |
| `ChatbotWebClient.vb`, `ChatbotWebClient.*.vb`, `ResponseClassifier.vb`, `ChatGPTChoiceGate.vb` | Browser operations, response classification and verification. |
| `ActivityLogWriter.vb`, `DownloadFileMover.vb`, `HistoryPreviewPair.vb`, `PreviewRenderer.vb` | Logging, file moves and image previews. |
| `ChromeLocator.vb`, `AppDataMigration.vb` | Chrome discovery and compatible local-data migration. |
| `Theming/` | Shared custom dark controls, glyphs and DPI-aware painting. |
| `Source/WebChatbotImageProcessor.Tests/` | Unified xUnit v3 regression project referencing the application. |
| `appveyor.yml` | Windows build, tests, framework-dependent x64 ZIP. |
| `.github/workflows/build.yml` | Build/test and SonarQube Cloud analysis. |
| `.agents/skills/web-chatbot-image-processor/`, `.claude/skills/web-chatbot-image-processor/` | Identical project skill copies; keep synchronized when editing. |
| `Docs/CHANGELOG.md`, `README.md` | Public release information. |

Before edits, inspect the actual working tree, project files, version metadata, CI and relevant tests. The repository slug is `ElektroStudios/Web-Chatbot-Image-Processor-WCIP`; Sonar project key is `ElektroStudios_Web-Chatbot-Image-Processor-WCIP`, organization `elektrostudios`. The product/executable names are `Web Chatbot Image Processor (WCIP)` and `WebChatbotImageProcessor.exe`. Keep root CLAUDE.md unchanged unless explicitly requested. Do not include generated build output, profiles, history, credentials, IDE caches or user settings in source archives.
