# Architecture

> Legend: **[V]** = verified from source/project files · **[A]** = assumption / inferred, needs confirmation · **[?]** = unknown

## 1. What this repository is

A collection of customizations for the **Microsoft Dynamics AX Retail POS SDK** (the "Retail POS" desktop app installed at `C:\Program Files (x86)\Microsoft Dynamics AX\60\Retail POS`). **[V]**

The POS loads custom DLLs from its `Extensions` folder. This repo produces those DLLs: **Services** (replace standard POS service implementations), **Triggers** (pre/post hooks around POS flows), and shared helper libraries. **[V]** (references point to `...\Retail POS\Extensions\*.dll`)

Referenced POS assemblies carry version `6.3.x.x` (e.g. `Microsoft.Dynamics.Retail.Pos.Contracts, Version=6.3.0.0`). **[V]** The exact AX/Retail release/CU this corresponds to is **[?]**.

Developer notes in [`READ THIS!!!.txt`](../READ%20THIS!!!.txt) (Indonesian) describe the folder roles. **[V]**

## 2. Repository layout

| Folder | Solution | Role |
|---|---|---|
| `Services/` | `Services/Services.sln` (43 projects) | POS service overrides (BlankOperations, EOD, SalesOrder, Printing, InteractionDefaults, …) **[V]** |
| `Triggers/` | `Triggers/Triggers.sln` (14 projects) | POS trigger implementations **[V]** |
| `APIAccess/` | `APIAccess/APIAccess.sln` | Shared library: HTTP/API calls, runtime URL lookup, shared static state **[V]** |
| `CPPayGopay/` | `CPPayGopay/InteractionDefaults.sln` | Fork of InteractionDefaults (assembly name `CPPayGoPay`) with custom `frmPayCustomerAccount` payment screen **[V]** |
| `PurchaseOrderReceiving/` | own `.sln` | PO/TO receiving. A second copy exists at `Services/PurchaseOrderReceiving/` **[V]** — which one is deployed is **[?]** |
| `Loyalty/` | (no .sln) | Loyalty service project **[V]** |
| `StringEncyptGenerator/` | own `.sln` | WinExe tool (`net6.0-windows`) that generates the encrypted password placed in `APIConfig.xml` **[V]** |
| `POS EDC BCA Full Source/` | `ServicesNew.sln`, `TriggersNew.sln` | Separate full SDK copy incl. `IPMS_Custom` → `GME_Custom.dll` (EDC/ECR payment helpers) **[V]** |
| `Backup/`, `Commerce Run-time/`, `POS/` | — | Backups / reference material / build output dir **[A]** |

Other solutions: `Services/Dialog/Dialog.sln`, `Services/EOD/EOD_1.sln`, `Services/InteractionDefaults/InteractionDefaults.sln`, `Services/Printing/Printing.sln`, `Services/PurchaseOrderReceiving/PurchaseOrderReceiving.sln`. **[V]**

## 3. Build configuration

- Most projects import [`vs.settings`](../vs.settings): default `TargetFrameworkVersion` **v4.5**, output to `$(SDKOutputPath)` = `<repo>\POS\bin\<Config>\`. **[V]**
- Projects that override the framework to **v4.8**: APIAccess, BlankOperations, Dialog, Discount, EOD, InteractionDefaults, Printing, PurchaseOrderReceiving, SalesOrder, StoreInventoryServices, and triggers Application/Customer/Discount/Item/Operation/Payment/Suspend/Transaction. **[V]** `BlankOperationCashierSales` and `RussiaItemTriggers` explicitly v4.5. **[V]**
- `BlankOperations` Debug output goes to a relative `..\..\..\..\AX\Retail POS\Extensions\` path. **[V]**
- **No `ProjectReference`s.** Projects reference each other as compiled DLLs via `HintPath` into the installed POS `Extensions` folder (e.g. BlankOperations → `APIAccess.dll`, `GME_Custom.dll`, `Item.dll`, `SalesOrder.dll`). **[V]** ⇒ build order matters and the POS must be installed on the build machine.
- Some HintPaths point to machine-specific locations (`..\Heron\Dll\`, `Users\it.application\Desktop\Retail POS\Transaction.DLL`, `DevExpress\Framework\`). **[V]** These break on other machines.
- Third-party: DevExpress v14.2 / v16.2 / v22.1 (mixed), MySqlConnector 2.1.13, Newtonsoft.Json 13.0.1, ZXing.Net 0.16.11, QRCoder 1.4.3, Microsoft.Owin 3.0.1. **[V]**
- No CI or build script in the repo. Deployment = copy built DLLs into `Retail POS\Extensions`. **[A]**

## 4. Runtime architecture

```mermaid
flowchart LR
    POS[Retail POS.exe] -->|loads| EXT[Extensions/*.dll]
    EXT --> SVC[Services<br/>BlankOperations, EOD, SalesOrder,<br/>InteractionDefaults, Printing ...]
    EXT --> TRG[Triggers<br/>Application, Transaction, Payment,<br/>Item, Operation ...]
    SVC --> API[APIAccess.dll]
    TRG --> API
    SVC --> GME[GME_Custom.dll<br/>EDC/ECR]
    TRG --> GME
    SVC & TRG -->|ADO.NET SqlConnection| DB[(Store channel DB<br/>SQL Server, ax.* + CP* tables)]
    SVC & TRG -->|TransactionServices.InvokeExtension| RTS[AX Real-time Service<br/>X++ methods]
    API -->|HttpWebRequest JSON| EXTAPI[External/internal APIs<br/>QRIS, Grab, Blibli, iZone, stock ...]
    SVC & TRG -->|SerialPort| HW[EDC terminals<br/>BCA ECR, BNI]
```

Shared state lives in **static fields** of `APIAccess.APIAccessClass` ([`APIAccess/APIAccess/Class1.cs`](../APIAccess/APIAccess/Class1.cs)) — e.g. API URL lists, `isB2b`, `isPlnTrans`, Grab/Blibli order context, `isPromoDiscTrans`. **[V]** These values persist across transactions until explicitly cleared (`APIFunction.clearRetailTransExtended()`).

## 5. Key execution flows

### 5.1 POS startup — `Triggers/ApplicationTriggers/ApplicationTriggers.cs`

```mermaid
sequenceDiagram
    participant POS
    participant AT as ApplicationTriggers
    participant CFG as Extensions\APIConfig.xml
    participant API as Config API
    participant RTS as AX RTS
    POS->>AT: ApplicationStart()
    AT->>AT: getDataSql()
    AT->>CFG: read urlAPI
    AT->>API: APIService.GetApiConfig(url, storeId, dataAreaId) POST
    API-->>AT: CPURLCONFIG[] + CPAPIURLQRIS[]
    AT->>AT: fill APIAccessClass.result*/QrisUrlConfig
    AT->>AT: checkTaxTable()
    AT->>RTS: InvokeExtension("getListTableFieldPOS")
    AT->>AT: checkCustomTablesAndFields() — exit POS if CP tables/fields missing
    AT->>AT: getThisMonthCancelledBlibli()
```

- `StoreId` is read from `Pos.exe.config` (`AxRetailPOS` node), `DataAreaID` from POS settings. **[V]**
- `PostLogon` checks `HasNewPriceToday(...)` and opens `BlankOperations.CP_PrintLabel.MainFormPrintLabel` if prices changed today. **[V]**
- Older MySQL-based URL lookup (`connectToDBOld`, `APIFunction.getMysqlConn`) is commented out. **[V]**

### 5.2 Runtime API URL resolution

Code never hard-codes most endpoint URLs. It calls `new APIAccessClass().getURLAPIByFuncName("<FuncName>")`, which matches against the list loaded at startup (supports `%` wildcard, case-insensitive) and throws `"Function not found : …"` if absent. **[V]** See [integration-map.md](integration-map.md) for function names.

### 5.3 Sale → payment → commit

| Stage | Hook | Custom behavior (verified) |
|---|---|---|
| Item added | `ItemTriggers.PreSale/PostSale`, `PreSetQty/PostSetQty` | Stock checks (`checkStock`, `checkStockOnHand` via API/RTS), tax table check, promo (`CPPROMOEDQTY*`, `CPPROMOCASHBACK`), price agreement lookup |
| Operation | `OperationTriggers.PreProcessOperation/PostProcessOperation` | Guards on pay/void/qty/customer operations, B2B customer params (`getB2bRetailParam`), PPN validation (`getPPNValidate`), promo discount header checks |
| Customer | `CustomerTriggers.PreCustomerSet` etc. | Customer validation, discount-payment check |
| Payment | `PaymentTriggers.PrePayment` | Blocks payment if transaction date ≠ today; tender allowed for promo (`IsTenderAllowedForPromo`); B2B must use Customer Order; stock check; voucher code; tender ↔ customer lock (`CPCUSTTENDERMAPTABLE`); BCA ECR via `CP_ECRBCA` |
| Custom pay screen | `InteractionDefaults` `frmPayCustomerAccount` | QRIS (BCA/ShopeePay) generate/inquiry/print, ECR BCA over COM port, Grab order status update |
| Save (in DB txn) | `TransactionTriggers.SaveTransaction` | Copies order info from `CPOrderTable` into `ax.RETAILTRANSACTIONTABLE` (`CPNoOrder`, `CPDateOrder`, `CPNameOrder`) |
| Before end | `TransactionTriggers.PreEndTransaction` | If `GME_Var.isPayTransaction` and BCA EDC response ≠ `"00"` → `ContinueOperation = false` |
| After end | `TransactionTriggers.PostEndTransaction` | `CPNEWPAYMENTPOS`, `CPTOPUPBNI`, `CPVOUCHERCODE`, Blibli status update, `AddItemTransaction` (stock API `AddItemMultipleAPI`), gift card receipt id (RTS), `updateDiscountRounding`, PLN token `topupPayment`, then `clearRetailTransExtended()` |

### 5.4 Blank operations — `Services/BlankOperations/BlankOperations.cs`

`BlankOperation(...)` switches on `operationInfo.OperationId` (string). IDs are configured on POS buttons. Selected verified IDs:

| ID | Handler | Purpose (from code/comments) |
|---|---|---|
| `1` | `getNoOrder` | Order number entry |
| `2` | `frmShowRetailTrx` | Show retail transactions |
| `4` | `CPRequestBNI` | BNI request |
| `6`, `7` | `clearCustomerEzeelink`, `redeemEzeelink` | Ezeelink loyalty |
| `8` | `getVoucherCode` | Voucher code |
| `9`–`11` | `CPLoveRemitt*`, `CPLoveInquiry` | Remittance flows **[A: business meaning]** |
| `14` | `CP_DailyOnHand` | Daily on-hand |
| `17`, `18` | `CPSettlementEDC` (`"19"`/`"10"`) | BCA EDC settlement / reprint last |
| `22`, `23` | custom discount payment / item | |
| `24` | `CheckStockForm.MainFormCheckStock` | Check stock |
| `26` | `CP_PrintLabel.MainFormPrintLabel` | Print shelf label |
| `27` | sets `isRetur = true` | Return flow |
| `90` | `CPStressTest` | Test |
| `100` | `TransactionServices.CheckConnection()` | RTS connectivity test |
| `108` | `CPPricingSimulator.PricingSimulator` | Pricing simulator |
| `PriceSync`, `ClearTransaction`, `ClearTransactionNoConfirm`, `PromoDiscNew`, `BliBliTransaction`, `TestAuto` | named operations | |

IDs `88`–`107` exist but purposes are not documented in code. **[?]**

### 5.5 End of day / shift — `Services/EOD/`

Uses `RETAILPOSBATCHTABLE`, `CPRETAILPOSBATCHTABLEEXTEND`, `CPNEWPAYMENTPOS`, `CPAMBILTUNAI`, `CPPOSONLINEORDER`; RTS `getInvoiceSalesOrder`, `getInvoiceOnlineSalesOrder`, `getSalesOrderSummary`; API `GetAmountCashOut`, `GetStockAXPFMPOC`. **[V]** (`BatchCalculation.cs`)

### 5.6 Customer orders — `Services/SalesOrder/`

RTS calls `postPackingSlip`, `postSalesInvoice`, `postSalesPayment`, `postSettlePayment`, `getPackingSlipInfo*`, `getCustTrans`. **[V]**

### 5.7 Purchase order receiving

RTS `getDataDocumentBuffer(Retur)`, `getPackingSlipInfoPO(Retur)`, `getPurchaseOrderRetur`, `updatePurchOrderQtyExp`, `getOtpPO`; API `GetStatusPOTO`, `UpdateStatusPOTO`, `AddItemMultipleAPI`; local table `CP_PURCHRECEIVEEXPLOCALTABLE`. **[V]**

## 6. Error handling & logging

- `LSRetailPosis.ApplicationExceptionHandler.HandleException(this.ToString(), ex)` — ~500 call sites; usually followed by `throw;`. **[V]**
- `LSRetailPosis.ApplicationLog.Log(source, msg, LogTraceLevel)` (~150) and `ApplicationLog.WriteAuditEntry` (8). **[V]**
- User-facing errors via `frmMessage` + `POSFormsManager.ShowPOSForm`, and `MessageBox.Show` (~380). **[V]**
- Windows Event Log: `APIFunction.LogErrorToEventViewer`. **[V]**
- `APIFunction.CallApi<TReq,TResp>` swallows exceptions and returns `null`. **[V]**
- HTTP calls disable TLS certificate validation (`ServerCertificateValidationCallback = … => true`). **[V]**
- No file-based logging found. **[V]**

## 7. Known structural risks

- Duplicate project copies (`PurchaseOrderReceiving` ×2, `InteractionDefaults` vs `CPPayGopay`, whole SDK under `POS EDC BCA Full Source`). **[V]**
- Very large files (`BlankOperations.cs`, `TransactionTriggers.cs` ~2.8k lines, `frmPayCustomerAccount.cs` ~4.5k lines). **[V]**
- Duplicated helpers across projects (`checkStock`, `checkDiscPayment`, `validateCustomer`, `getFolderPath`, `findPriceAgreement`). **[V]**
- Some source files use a legacy (non-UTF-8) encoding, e.g. `Triggers/TransactionTriggers/TransactionTriggers.cs`. **[V]**
- Credentials appear in source/config (see [troubleshooting.md](troubleshooting.md#security-findings)). **[V]**
