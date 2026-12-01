# Project Context

**CP_RetailPOSSDK** — customizations (Services + Triggers DLLs) for the Microsoft Dynamics AX Retail POS desktop app, used by CP retail stores (Indonesia). UI messages and many comments are in Indonesian.

## Environment
- POS install (reference DLLs + deploy target): `C:\Program Files (x86)\Microsoft Dynamics AX\60\Retail POS` → custom DLLs go in `Extensions\`.
- Referenced POS assemblies: version `6.3.x`. Exact AX release/CU: unknown.
- .NET Framework: v4.5 default (`vs.settings`), many custom projects v4.8. `StringEncyptGenerator` is .NET 6.
- Store DB: SQL Server, schemas `ax`, `dbo`, `crt`. Example dev DB: `DYNAMICS01\DEVPRISQLSVR` / `JTJDRN1StoreDev`.
- Installed POS DLLs may be decompiled with `ilspycmd` to check real APIs.

## Branches & folders
- `main` = daily development; `staging` = test deploy; `prod` = production deploy. Branch `dev` is unused. Old branches (`production`, `production-new`, `current-production`, `Production_2026`) are kept — never delete.
- Hotfix: branch from `prod` → merge to `prod` → merge back to `main`.
- Working copy: `C:\Users\yonathan.winata\Documents\GitHub\Production\CP_RetailPOSSDK`.

## Where things are
| Need | Look in |
|---|---|
| New POS button feature | `Services/BlankOperations/BlankOperations.cs` (`switch (operationInfo.OperationId)`) |
| Hook into sale/payment/commit | `Triggers/*Triggers/*.cs` |
| External API call | `APIAccess/APIAccess/APIFunction.cs` + URL via `getURLAPIByFuncName` |
| Custom payment screen | `Services/InteractionDefaults/WinFormsTouch/frmPayCustomerAccount.cs` (fork: `CPPayGopay/`) |
| Startup / config load | `Triggers/ApplicationTriggers/ApplicationTriggers.cs` |
| EOD | `Services/EOD/` |
| Customer orders | `Services/SalesOrder/` |

## Docs
- [docs/architecture.md](../docs/architecture.md)
- [docs/database-map.md](../docs/database-map.md)
- [docs/integration-map.md](../docs/integration-map.md)
- [docs/troubleshooting.md](../docs/troubleshooting.md)
- [.ai/coding-rules.md](coding-rules.md)
