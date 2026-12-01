# Integration Map

> **[V]** verified in source · **[A]** assumption · **[?]** unknown. Endpoint URLs and credentials are intentionally **not** listed.

## 1. Configuration sources

| Source | Location | Contents (names only) |
|---|---|---|
| `APIConfig.xml` | `<POS install>\Extensions\APIConfig.xml` (not in repo) | `<configuration><folderpath urlAPI=… connectionString=… passSQL=…/>` — read by `getFolderPathConfig(path, attr)` **[V]** |
| `Pos.exe.config` | `<POS install>\Pos.exe.config` | `<AxRetailPOS StoreId=…>` read by `ApplicationTriggers.getFolderPath` **[V]** |
| Config API response | `APIService.GetApiConfig` (POST `{DATAAREAID, STOREID}`) | `CPURLCONFIG[]` → `FUNCNAME`, `URL`, `ISUSINGSERVICEREFERENCE`, `SERVICEREFERENCENAME`; `CPAPIURLQRIS[]` keyed by `PAYMENTMETHODNAME` **[V]** |
| `StringEncyptGenerator` | `StringEncyptGenerator/` | Generates the encrypted `passSQL` value (TripleDES) **[V]** |

## 2. AX Real-time Service (RTS) extension methods

Called as `Application.TransactionServices.InvokeExtension("<method>", args...)`; result is `ReadOnlyCollection<object>` — code reads `[1]` (bool success), `[2]` (error message), `[3]+` (payload, often XML). **[V]** The X++ implementations live in AX, not in this repo. **[?]**

| Area | Methods | Callers |
|---|---|---|
| Stock | `getStockOnHand`, `getStockOnHandList`, `getStockOnHandMulti`, `getStockOnHandMultiNew`, `getStockOnHandSingle` | APIAccess, BlankOperations, ItemTriggers, PurchaseOrderReceiving |
| Customer / B2B | `getB2bRetailParam`, `getCustTrans`, `getPPNValidate` | BlankOperations, SalesOrder, Customer/Operation triggers |
| Customer orders | `postPackingSlip`, `postSalesInvoice`, `postSalesPayment`, `postSettlePayment`, `getPackingSlipInfoHeader/Details/Footer` | `Services/SalesOrder/WinFormsTouch` |
| Invoices / EOD | `getInvoiceSalesOrder`, `getInvoiceOnlineSalesOrder`, `getSalesOrderSummary`, `getDPP2025Status` | EOD, Printing, BlankOperations |
| Purchase / transfer | `getDataDocumentBuffer`, `getDataDocumentBufferRetur`, `getPackingSlipInfoPO`, `getPackingSlipInfoPORetur`, `getPurchaseOrderRetur`, `updatePurchOrderQtyExp`, `getListPOFormat`, `getListTOFormat`, `getOtpPO` | PurchaseOrderReceiving (both copies) |
| Vouchers / gift cards | `checkCustVoucherCode`, `validateVoucherCode`, `useVoucher`, `updateStatusVoucher`, `updateGiftCardReceiptId`, `getInputStatus` | BlankOperations, Payment/Transaction triggers, GiftCard |
| Loyalty | `getLoyaltyDetail` | BlankOperations, InteractionDefaults, Printing |
| System | `getListTableFieldPOS` (startup schema check), `getRetailParamJobId`, `executeDistributionSchedule`, `getSalesDataNotification`, `getItemList` (PLN), `myTestMethod` | ApplicationTriggers, BlankOperations |

Connectivity test: `Application.TransactionServices.CheckConnection()` (blank op `100`). **[V]**

## 3. HTTP APIs (resolved by function name)

Pattern **[V]**:
```csharp
string url = new APIAccess.APIAccessClass().getURLAPIByFuncName("<FuncName>");
```
Most calls use `HttpWebRequest` POST + JSON (`MyJsonConverter` / `JsonConvert`), TLS 1.0–1.2 enabled, certificate validation disabled, static `Authorization` header. Generic helper: `APIFunction.CallApi<TRequest,TResponse>` (returns `null` on any error). **[V]**

| FuncName (as used in code) | Purpose (from code) | Main callers |
|---|---|---|
| `GetStockAX%` (wildcard) | Stock on hand | BlankOperations (CheckStock, PrintLabel, Blibli), Item/Payment triggers, SalesOrder, PO |
| `GetItemAPI` | Item lookup | BlankOperations, Item/Payment triggers, SalesOrder |
| `AddItemMultipleAPI` | Push sold/received item qty (`APIFunction.addItemMultiple`) | `TransactionTriggers.AddItemTransaction`, PO receiving, SalesOrder |
| `GetDOHAPI` | Days-on-hand **[A]** | BlankOperations |
| `GetStatusPOTO`, `UpdateStatusPOTO` | PO/TO status | Services/PurchaseOrderReceiving |
| `GetAmountCashOut`, `GetStockAXPFMPOC` | EOD figures | Services/EOD |
| `GetOnlineOrderAPI` | Online orders (`APIFunction.getOnlineOrder`) | BlankOperations |
| `GetGRABMARTAPI`, `GetOrderStatusGRABMART`, `UpdateOrderGrabAPI`, `CancelOrderGrabAPI`, `ReqCancelGrabAPI` | GrabMart orders (`APIFunction.GrabMartAPI`, `CPGrabOrder`) | BlankOperations, InteractionDefaults |
| `GetBlibliOrderAPI`, `getBlibliOrderList`, `CreatePackageBlibliAPI`, `FulfillOrderBlibliAPI`, `CancelOrderBlibliAPI`, `UpdateStatusTransBlibli` | Blibli orders (`APIFunction.BlibliOrderAPI`, `CPIBLIBLIORDERS/`) | BlankOperations, ApplicationTriggers, TransactionTriggers, InteractionDefaults |
| `InquiryTransaction`, `Payment`, `CheckTrans` | iZone / PLN (`APIFunction.IzoneAPI`, `CP_IZone/PLN/`) | BlankOperations, TransactionTriggers (`topupPayment`) |

Other function names are built at runtime from variables and could not be enumerated statically. **[?]**

## 4. Payment integrations

```mermaid
flowchart TB
    PAY[Payment step] --> PT[PaymentTriggers.PrePayment]
    PAY --> FRM[InteractionDefaults / CPPayGopay<br/>frmPayCustomerAccount]
    FRM -->|SerialPort| ECR[BCA ECR / EDC]
    FRM -->|HTTP| QRIS[QRIS BCA / ShopeePay]
    PT -->|SerialPort| ECR
    BO[BlankOperations] -->|SerialPort| BNI[BNI TapCash]
    BO --> SET[CPSettlementEDC]
    TT[TransactionTriggers.PostEndTransaction] --> DB[(CPNEWPAYMENTPOS / CPAMBILTUNAI)]
    GME[GME_Custom.dll<br/>GME_Var / queryData / IntegrationService] -.state.- FRM & PT & TT
```

| Integration | Where | Notes |
|---|---|---|
| **BCA ECR / EDC** (serial) | `frmPayCustomerAccount.requestECRBCA`, `receiveThreadBCA`, `flushCOMPort`; `PaymentTriggers.CP_ECRBCA`, `DataReceivedHandler`; `BlankOperations/CPPayECR.cs`, `CPECRPayment.cs`, `CPSettlementEDC.cs` | Response code `"00"` = approved; `PreEndTransaction` blocks commit otherwise (`GME_Var.respCodeBCA`) **[V]** |
| **QRIS BCA** | `frmPayCustomerAccount.downloadQR`, `requestInquiryQRISBCA`, `printQR`, `PrintQRIS` | URLs from `APIAccessClass.QrisUrlConfig` **[V]** |
| **ShopeePay QR** | `APIFunction.generateQRShopeePay`, `inquiryStatusPaymentShopeePay`, `invalidateQRShopeePay` | **[V]** |
| **GoPay** | `Services/BlankOperations/CPPayGoPay.cs` | Extent of use **[?]** |
| **BNI TapCash top-up** | `CPRequestBNI.cs` (serial), `TransactionTriggers.CPTOPUPBNI` | **[V]** |
| **Gift card / voucher** | GiftCard service, `CPVOUCHERCODE`, RTS voucher methods | **[V]** |
| **Ezeelink loyalty** | `CPRedeemEZ`, `CPCheckBalanceEZ`, `CPSearchCustomerEZ`, `TransactionTriggers.EarnPoint/getRedeemValue` | `CPAPIEZEELINK` call is commented out in `PostEndTransaction` **[V]**; current status **[?]** |
| **GME_Custom** | `POS EDC BCA Full Source/Services/Services/IPMS_Custom` → `GME_Custom.dll` | Shared EDC state (`GME_Var`), `queryData`, `IntegrationService` **[V]** |

Mandiri EDC handling is present only as commented code. **[V]**

## 5. Hardware / OS

- Serial ports (`System.IO.Ports.SerialPort`): EDC/ECR, BNI reader, cash drawer (`Services/Peripherals/CashDrawer.cs`). Port names/baud rates come from code/config per feature. **[V]** Exact settings per store **[?]**.
- Printing: `System.Drawing.Printing` for QR/receipts/labels; POS receipt layouts via `RETAILFORMLAYOUT`. **[V]**
- Windows Event Log via `APIFunction.LogErrorToEventViewer`. **[V]**
- Windows services can be started/stopped from `ApplicationTriggers.StartService/StopService`. **[V]** (which service **[?]**)

## 6. Third-party libraries

| Library | Version | Used by |
|---|---|---|
| DevExpress WinForms | 14.2, 16.2, 22.1 (mixed) | UI forms across Services |
| MySqlConnector | 2.1.13 | APIAccess (legacy URL config) |
| Newtonsoft.Json | 13.0.1 | ItemTriggers, TransactionTriggers, BlankOperations |
| ZXing.Net | 0.16.11 | BlankOperations (barcodes) |
| QRCoder | 1.4.3 | InteractionDefaults (QR) |
| Microsoft.Owin / Owin | 3.0.1 / 1.0 | ItemTriggers (purpose **[?]**) |
