# Coding Rules

Derived from existing code conventions in this repo. Follow the surrounding code over these rules when they conflict.

## Language & framework
- C# for .NET Framework (4.5/4.8). Match the C# style already in the file; the Visual Studio/compiler version used for builds is not recorded in the repo, so avoid newer language features unless you've confirmed they build.
- WinForms + DevExpress for UI; show POS dialogs with `LSRetailPosis.POSProcesses.frmMessage` + `POSFormsManager.ShowPOSForm(...)`.

## POS integration
- New button features: add a `case "<Id>":` in `BlankOperations.BlankOperation` and put logic in a separate method/form. Check the ID is unused first (numeric and named IDs both exist).
- Triggers: keep the `ApplicationLog.Log(...)` line at the top of each trigger method. Use `preTriggerResult.ContinueOperation = false` + message to block an operation.
- Never throw from `SaveTransaction` unless you intend to roll back the POS save.
- Use `ApplicationSettings.Database.LocalConnection` for the store DB, `ApplicationSettings.Terminal.StoreId` / `InventLocationId`, `ApplicationSettings.Database.DATAAREAID`.
- AX calls: `Application.TransactionServices.InvokeExtension("method", args)`; check `[1]` (success) before reading `[3]`.
- External URLs: resolve via `new APIAccess.APIAccessClass().getURLAPIByFuncName("FuncName")`. Never hard-code URLs.
- Shared state in `APIAccess.APIAccessClass` statics persists across transactions — clear what you set.

## SQL
- Parameterized `SqlCommand` only (`@PARAM`). Never concatenate user input.
- Open/close connections in `try/finally` (pattern used in `checkDiscPayment`, `findPriceAgreementCustom`).
- Custom tables: `ax.CP*` naming, upper-case column names, NOT NULL with defaults, include `DATAAREAID` (and `STOREID` where relevant). New tables may need registering for the startup schema check (`getListTableFieldPOS`).
- Keep DDL scripts with the feature and run them on dev → staging → prod.

## Errors & logging
- `catch (Exception ex) { LSRetailPosis.ApplicationExceptionHandler.HandleException(this.ToString(), ex); throw; }` is the standard pattern.
- User-facing messages in Indonesian, consistent with existing text.

## Safety
- No credentials, tokens, or connection strings in code or committed config.
- Preserve file encoding (some files are legacy codepage, not UTF-8).
- Don't edit `POS EDC BCA Full Source/`, `Backup/` unless explicitly asked.
- Mark changes with a short comment `// <desc> - <author> <ddMMyyyy>` as existing code does.
