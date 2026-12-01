# CLAUDE.md

Follow [AGENTS.md](AGENTS.md) (safety rules) first.

Context & rules:
- @.ai/project-context.md
- @.ai/coding-rules.md

Reference when relevant (not auto-loaded):
- docs/architecture.md — flows, blank operation IDs, triggers
- docs/database-map.md — tables, stored procedures
- docs/integration-map.md — RTS methods, API FuncNames, payments
- docs/troubleshooting.md — error messages → causes

Claude-specific:
- Use `ilspycmd` to decompile installed POS DLLs when an API is unclear.
- Use `sqlcmd -E` for read-only DB checks; ask before any DDL/DML.
- Keep user-facing replies short; the user may write in Indonesian or English — answer in the same language.
