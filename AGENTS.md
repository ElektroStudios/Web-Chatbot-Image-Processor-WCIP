# Repository Instructions

## Mandatory Project Skill

Always use the `web-chatbot-image-processor` skill when developing, reviewing,
fixing, refactoring, testing, documenting, versioning or
releasing the code in this repository. `web-chatbot-image-processor` is the mandatory WCIP repository skill.

### Agent-specific skill resolution

Load the skill from the directory appropriate to the
current agent environment:

- OpenAI Codex:
  `.agents/skills/web-chatbot-image-processor/SKILL.md`

- Anthropic Claude:
  `.claude/skills/web-chatbot-image-processor/SKILL.md`

- Other agents:
  Prefer their native skill discovery mechanism.
  Otherwise, use the `.agents/skills/` version.

Load only one version of the skill.
Do not merge or simultaneously load provider-specific
versions of the same skill.

If the preferred version is unavailable, fall back to
the `.agents/skills/` version, if available.

Resolve all reference documents and scripts relative
to the selected skill directory.

Read all relevant reference documents required by the
selected skill and follow its Definition of Done checklist.

If a more specialized skill in the same directory applies
to the task, use it for that part of the work.

If no version of the skill is accessible, explicitly
report this limitation. Do not invent its instructions
or claim compliance with an unread skill.

## General Requirements

- Preserve existing functionality and avoid regressions.
- Repository-specific conventions take precedence over
  general-purpose coding skills.
- Explicit user instructions take precedence over
  skill defaults.
- Never commit or push changes unless explicitly authorized.
- Preserve existing uncommitted changes.
- Always report actual verification results and distinguish
  static analysis, compilation and executed tests.
- Never claim that unexecuted tests have passed.

## WCIP-specific requirements

- Use the actual VB.NET Windows Forms solution at `Source/WebChatbotImageProcessor.sln` and the Windows x64, .NET 8 target. Keep the project framework and assembly version unless explicitly requested.
- Never perform a collection scan, file hash, bulk history serialization or large file operation synchronously on the UI thread. Batch history mutations and preserve the previous committed state on cancellation/failure.
- Use the single xUnit v3 regression project in `Source/WebChatbotImageProcessor.Tests/`, with a project reference to the application, a VSTest-compatible runner, real STA message loops for UI tests, deterministic fixtures and bounded waits. Keep the project registered in the solution and execute it through CI.
- Preserve provider-local data and compatibility with older history. Reset only the requested history, after confirmation and backup. Do not change unrelated prompts, browser behavior or profiles.
- Keep AppVeyor and SonarQube Cloud aligned with the actual solution. Do not suppress warnings or skip tests to obtain a successful status.

- Every application button has a meaningful tooltip. Use distinct semantic accents for reset (amber), rejected (IndianRed) and completed (green). History mutation actions require an actual selected row. During queue processing, exclude the active job and commit confirmed batches immediately through a serialized history writer; synchronize admitted queue references, and block mutations during scans, manual commits and other exclusive operations. Deletion removes history records only, after confirmation and backup. Text editors show the shared blue focus border without replacing native text painting.
