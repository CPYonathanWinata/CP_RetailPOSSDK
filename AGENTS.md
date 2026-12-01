# AGENTS.md

Instructions for AI coding agents working in this repository.

## Read first
- [.ai/project-context.md](.ai/project-context.md) — what this is, environment, branches, where things are
- [.ai/coding-rules.md](.ai/coding-rules.md) — conventions to follow
- [docs/](docs/) — architecture, database map, integration map, troubleshooting

## Safety rules
1. Microsoft Dynamics AX Retail POS SDK customizations (C#, .NET Framework). Code runs inside live store POS terminals — be conservative.
2. Never commit secrets (passwords, connection strings, API keys, tokens). Don't copy existing ones into new code or docs.
3. Don't modify `.sln` / `.csproj` / `vs.settings` unless asked.
4. Don't touch `POS EDC BCA Full Source/` or `Backup/` unless asked.
5. Preserve file encoding; many `.cs` files are not UTF-8.
6. SQL: parameterized only. No DDL/DML against shared databases without explicit approval; prefer providing a script.
7. Git: work on `main`; deploy via `staging` → `prod`; hotfix from `prod`. Never delete the old branches (`production`, `production-new`, `current-production`, `Production_2026`). Don't push or merge without approval.
8. Building requires the POS installed locally (DLL HintPaths point to `C:\Program Files (x86)\Microsoft Dynamics AX\60\Retail POS`). If you can't build, say so.
9. Don't invent AX/RTS methods or tables — verify in code, the database, or by decompiling the installed POS DLLs.
