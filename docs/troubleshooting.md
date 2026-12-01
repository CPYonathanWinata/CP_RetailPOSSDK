# Troubleshooting

> Based on messages and checks found in source. **[V]** verified · **[A]** assumption.

## 1. POS fails at startup

| Symptom | Cause in code | Check |
|---|---|---|
| `API call failed: … Silakan restart modem & router …` | `APIService.GetApiConfig` HTTP call failed (`APIAccess/APIAccess/APIFunction.cs`) **[V]** | Network to config API; `urlAPI` in `Extensions\APIConfig.xml`; TLS/proxy |
| `Tidak ada data toko {StoreId} pada konfigurasi API Table` | Config API returned no `CPURLCONFIG` rows for store/company **[V]** | Store row exists & active in API config table; `StoreId` in `Pos.exe.config` |
| POS closes right after start | `checkCustomTablesAndFields` or `checkTaxTable` returned false → `ApplicationExit` (`Triggers/ApplicationTriggers/ApplicationTriggers.cs`) **[V]** | Missing CP table/field in store DB vs list from RTS `getListTableFieldPOS`; run missing table scripts |
| `The locale must be Brazil…` | Standard SDK check in `ApplicationStart` **[V]** | Functionality profile locale |

## 2. Runtime API errors

| Symptom | Cause | Check |
|---|---|---|
| `Function not found : <name>, Please contact your ItSupport` | `APIAccessClass.getURLAPIByFuncName` did not find the function in the list loaded at startup **[V]** | Add/activate the FUNCNAME for the store in API config; restart POS (list is loaded only at `ApplicationStart`) |
| API feature silently does nothing / null | `APIFunction.CallApi` returns `null` on any exception **[V]** | Inspect network; add logging around the caller |
| Errors after an earlier transaction | Static state in `APIAccessClass` not cleared (e.g. Grab/Blibli/PLN flags) **[A]** | `clearRetailTransExtended()` runs only in `PostEndTransaction`; void/cancel paths may leave state |

## 3. RTS (AX Real-time Service)

- Blank operation `100` runs `TransactionServices.CheckConnection()` and shows the result. **[V]**
- `InvokeExtension` results: index `[1]` success flag, `[2]` error message. Callers often index `[3]` directly — a failed call may cause `ArgumentOutOfRange`/`NullReference`. **[V]**
- RTS method missing in AX → exception at call site. **[A]**

## 4. Payment

| Symptom | Cause | Check |
|---|---|---|
| Transaction can't be concluded after BCA EDC | `PreEndTransaction` sets `ContinueOperation = false` when `GME_Var.isEDCBCA` and `respCodeBCA != "00"` **[V]** | EDC response; COM port; retry/void |
| `Tanggal input berbeda dengan tanggal pembayaran…` | `PaymentTriggers.PrePayment`: transaction start date ≠ today **[V]** | Void and re-enter transaction |
| `Customer … diharuskan membuat Customer Order…` | B2B customer (`isB2b` = 1/2) paying in normal sale **[V]** | Use customer order flow |
| `Please Choose Correct Customer for this Payment` | Tender locked to customer (`CPCUSTTENDERMAPTABLE`) **[V]** | Mapping table |
| `For this customer you have to 'Add Voucher Code'…` | `checkCustVoucherCode` true and no voucher entered **[V]** | Use voucher blank operation (`8`) |
| QRIS not generated | Missing `CPAPIURLQRIS` entry for payment method in config API **[A]** | `APIAccessClass.QrisUrlConfig` keys |
| Serial port busy / no response | COM port held by another process; `flushCOMPort` **[A]** | Device Manager, close other apps |

## 5. Build problems

| Symptom | Cause |
|---|---|
| Missing reference `APIAccess`, `GME_Custom`, `Item`, `SalesOrder`, … | Projects reference **compiled DLLs in the installed POS `Extensions` folder**, not project refs **[V]**. Build/deploy dependencies first (APIAccess → GME_Custom → Services → Triggers) **[A]** |
| Missing `Transaction.DLL`, `POSProcesses.DLL`, Prism | Some HintPaths point to `..\Heron\Dll\` or `Users\it.application\Desktop\Retail POS\` **[V]**; repoint to the POS install folder |
| DevExpress version conflicts | Projects mix DevExpress 14.2/16.2/22.1 **[V]** |
| Built DLL not where expected | `vs.settings` outputs to `<repo>\POS\bin\<Config>`; BlankOperations Debug outputs to a relative `AX\Retail POS\Extensions` path **[V]** |
| Garbled Indonesian text after edit | Some `.cs` files are not UTF-8 (legacy codepage) **[V]**; keep original encoding |

## 6. Logs

- POS application log via `LSRetailPosis.ApplicationLog` (location defined by POS config **[A]**).
- Exceptions via `ApplicationExceptionHandler.HandleException`.
- Windows Event Viewer entries from `APIFunction.LogErrorToEventViewer`. **[V]**

## Security findings

Found during analysis — values deliberately **not** reproduced:

- Hard-coded / commented credentials or connection strings, and a hard-coded decryption secret, in: `APIAccess/APIAccess/APIFunction.cs` (~L639–661), `APIAccess/APIAccess/Class1.cs` (~L263–277), `Triggers/ApplicationTriggers/ApplicationTriggers.cs` (`connectToDBOld`), `PurchaseOrderReceiving/**/frmPurchaseOrder*.cs`, `CPPayGopay/WinFormsTouch/LogOnForm.cs`, `ManagerAccessForm.cs`, `Services/BlankOperations/app.config`, `CP_DailyOnHand.cs`, `frmShowNotification.cs`, `Services/Customer/WinFormsTouch/frmNewCustomer.cs`. Some may be false positives — review manually.
- TLS certificate validation is disabled for all HTTP calls. **[V]**
- Recommendation: rotate any real credentials found, move them to protected config, and purge from git history if needed.
