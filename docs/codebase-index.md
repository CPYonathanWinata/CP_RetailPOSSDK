# Codebase Index

Quick reference untuk menemukan lokasi source code. Disusun dari eksplorasi sebelumnya (lihat [architecture.md](architecture.md), [database-map.md](database-map.md), [integration-map.md](integration-map.md)); bukan hasil scan ulang semua solution.

**Status:** ✅ Terverifikasi = logika dibaca langsung · 🔎 Teridentifikasi = dari pencarian pemakaian (tabel/RTS/API/method), isi detail belum dibaca · ⚠️ Belum diverifikasi = fungsi belum dipastikan.

Namespace prefix `MDRP` = `Microsoft.Dynamics.Retail.Pos`.

## 1. Entry point & konfigurasi

| Class | Namespace | File | Fungsi | Hubungan | Status |
|---|---|---|---|---|---|
| `ApplicationTriggers` | `MDRP.ApplicationTriggers` | `Triggers/ApplicationTriggers/ApplicationTriggers.cs` | `ApplicationStart` → `getDataSql()`: load URL API, cek tabel tax & tabel/field CP (POS exit bila gagal), cek Blibli batal; `PostLogon` buka Print Label bila ada harga baru | Memanggil `APIFunction.APIService.GetApiConfig`, RTS `getListTableFieldPOS`, `APIFunction.DatabaseHelper`, `MainFormPrintLabel` | ✅ |
| `SecureStringManager`, `TripleDes` | `MDRP.ApplicationTriggers` | idem | Enkripsi/dekripsi password config (jalur MySQL lama) | Dipakai `connectToDBOld` (di-comment) | 🔎 |
| `vs.settings` | — | `vs.settings` | Framework default v4.5, output `$(SDKOutputPath)` = `POS\bin\` | Di-import mayoritas `.csproj` | ✅ |
| `APIConfig.xml` | — | `<POS>\Extensions\APIConfig.xml` (di luar repo) | Atribut `urlAPI`, `connectionString`, `passSQL` | Dibaca `getFolderPathConfig` | ✅ |
| `Pos.exe.config` | — | `<POS>\Pos.exe.config` (di luar repo) | Node `AxRetailPOS` → `StoreId` | Dibaca `getFolderPath` | ✅ |
| `StringEncyptGenerator` | Belum diverifikasi | `StringEncyptGenerator/StringEncyptGenerator/` | Tool .NET 6 WinExe untuk generate password terenkripsi `APIConfig.xml` (menurut `READ THIS!!!.txt`) | — | ⚠️ |

## 2. Shared library — APIAccess (`APIAccess.dll`)

| Class | Namespace | File | Fungsi | Hubungan | Status |
|---|---|---|---|---|---|
| `APIAccessClass` | `APIAccess` | `APIAccess/APIAccess/Class1.cs` | State static global (list URL API, `QrisUrlConfig`, flag B2B/PLN/Grab/Blibli/promo); `getURLAPIByFuncName` (match nama fungsi, wildcard `%`) | Dipakai hampir semua Services & Triggers | ✅ |
| `MySQLConnect`, `TripleDes` | `APIAccess` | idem | Koneksi MySQL lama untuk `CPURLCONFIG` | Sudah diganti `APIService` | 🔎 |
| `APIFunction` | `APIAccess` | `APIAccess/APIAccess/APIFunction.cs` | Kumpulan fungsi: cek stok (API/AX), `addItemMultiple`, ShopeePay QR, online order, price agreement custom, rounding, `checkPositiveStatus`, `LogErrorToEventViewer`, `clearRetailTransExtended`, `CallApi<TReq,TResp>` | Dipanggil Triggers & BlankOperations | 🔎 (`CallApi`, `findPriceAgreementCustom` ✅) |
| `APIFunction.APIService` | `APIAccess` | idem | `GetApiConfig`: POST store/company → isi `CPURLCONFIG` & `CPAPIURLQRIS` ke `APIAccessClass` | Dipanggil `ApplicationTriggers.connectToDB` | ✅ |
| `APIFunction.DatabaseHelper` | `APIAccess` | idem | `CheckExistTable`, `CheckExistField` | Dipakai `checkCustomTablesAndFields` | 🔎 |
| `APIFunction.IzoneAPI` | `APIAccess` | idem | iZone (cek saldo, inquiry, payment) | `CP_IZone/*`, `TransactionTriggers.topupPayment` | 🔎 |
| `APIFunction.GrabMartAPI` | `APIAccess` | idem | Order GrabMart | `CPGrabOrder`, `frmPayCustomerAccount` | 🔎 |
| `APIFunction.BlibliOrderAPI` | `APIAccess` | idem | Order Blibli | `CPIBLIBLIORDERS/*`, `TransactionTriggers` | 🔎 |
| `APIFunction.MyJsonConverter` | `APIAccess` | idem | Serialize/deserialize JSON | Semua call API | 🔎 |
| `APIParameter` (+ ±80 DTO) | `APIAccess` | `APIAccess/APIAccess/APIParameter.cs` | DTO request/response API (stok, ShopeePay, Grab, Blibli, iZone, PO status, config, rounding) | Dipakai `APIFunction` | 🔎 |

## 3. Transaction triggers

| Class | Namespace | File | Fungsi | Hubungan | Status |
|---|---|---|---|---|---|
| `TransactionTriggers` | `MDRP.TransactionTriggers` | `Triggers/TransactionTriggers/TransactionTriggers.cs` | `SaveTransaction`: salin data `CPOrderTable` ke `ax.RETAILTRANSACTIONTABLE`; `PreEndTransaction`: blokir bila EDC BCA ≠ `00`; `PostEndTransaction`: `CPNEWPAYMENTPOS`, `CPTOPUPBNI`, `CPVOUCHERCODE`, Blibli, `AddItemTransaction`, gift card, rounding, PLN, reset state | `GME_Var`, `APIAccessClass`, `APIFunction`, RTS `updateGiftCardReceiptId` | ✅ (sub-method 🔎) |
| `ItemTriggers` | `MDRP.ItemTriggers` | `Triggers/ItemTriggers/ItemTriggers.cs` | Pre/PostSale, Pre/PostSetQty, PreVoidItem: cek stok, cek tax, promo (`calculatePromoDiscount`, `selectPromoItem`), price agreement | API `GetStockAX%`, `GetItemAPI`; RTS `getStockOnHand*` | 🔎 |
| `OperationTriggers` | `MDRP.OperationTriggers` | `Triggers/OperationTriggers/OperationTriggers.cs` | Pre/PostProcessOperation untuk operasi pay/void/qty/customer/blank op; parameter B2B, price/discount agreement customer | RTS `getB2bRetailParam`, `getPPNValidate`; `CPPROMODISCOUNTHEADER` | 🔎 |
| `CustomerTriggers` | `MDRP.CustomerTriggers` | `Triggers/CustomerTriggers/CustomerTriggers.cs` | Validasi customer, cek discount payment | RTS `getB2bRetailParam` | 🔎 |
| `DiscountTriggers` | `MDRP.DiscountTriggers` | `Triggers/DiscountTriggers/DiscountTriggers.cs` | Post total discount, info code diskon, `checkDiscPayment` | `CPPROMOCASHBACK` | 🔎 |
| `SuspendTriggers` | `MDRP.SuspendTriggers` | `Triggers/SuspendTriggers/SuspendTriggers.cs` | Hook suspend/recall (isi minim) | — | 🔎 |

## 4. Payment

| Class | Namespace | File | Fungsi | Hubungan | Status |
|---|---|---|---|---|---|
| `PaymentTriggers` | `MDRP.PaymentTriggers` | `Triggers/PaymentTriggers/PaymentTriggers.cs` | `PrePayment`: blokir tanggal beda, tender vs promo, B2B wajib Customer Order, cek stok, voucher, lock tender-customer; ECR BCA (`CP_ECRBCA`, serial) | `CPCUSTTENDERMAPTABLE`, `CPPROMODISCOUNTPAYMENTMETHOD`, RTS `checkCustVoucherCode` | ✅ (`PrePayment`) |
| `CP_FormPayment` | `PaymentTriggers` (beda dari namespace project) | `Triggers/PaymentTriggers/CP_FormPayment.cs` | Form payment custom | Dipanggil `PaymentTriggers.CP_PaymentForm` | ⚠️ |
| `frmPayCustomerAccount` | `MDRP.Interaction` | `Services/InteractionDefaults/WinFormsTouch/frmPayCustomerAccount.cs` | Layar bayar custom: QRIS BCA (generate/inquiry/print), ECR BCA via COM port, update status GrabMart, admin fee | `APIAccessClass.QrisUrlConfig`, `GME_Custom`, `CPBANKADM`, `CPEPAYMAPPING` | 🔎 (dari nama method & pemakaian) |
| `frmPayCustomerAccount` (fork) | `MDRP.Interaction` | `CPPayGopay/WinFormsTouch/frmPayCustomerAccount.cs` | Versi lain (assembly `CPPayGoPay`), file berbeda | Yang dideploy: belum diketahui | ⚠️ |
| `CPPayECR`, `CPECRPayment` | `MDRP.BlankOperations` | `Services/BlankOperations/CPPayECR.cs`, `CPECRPayment.cs` | Pembayaran ECR | `GME_Custom` | ⚠️ |
| `CPSettlementEDC` | `MDRP.BlankOperations` | `Services/BlankOperations/CPSettlementEDC.cs` | Settlement BCA (op `17`, param `"19"`) & reprint terakhir (op `18`, param `"10"`) | Dipanggil `BlankOperations` | 🔎 |
| `CPRequestBNI` | `MDRP.BlankOperations` | `Services/BlankOperations/CPRequestBNI.cs` | Request BNI via SerialPort (op `4`) | `TransactionTriggers.CPTOPUPBNI` | 🔎 |
| `CPPayGoPay` | `MDRP.BlankOperations` | `Services/BlankOperations/CPPayGoPay.cs` | Belum diverifikasi | `GME_Custom` | ⚠️ |
| `GME_Custom` (`GME_Var`, `queryData`, `IntegrationService`) | Belum diverifikasi | `POS EDC BCA Full Source/Services/Services/IPMS_Custom/` | Helper EDC/ECR; state `GME_Var.isPayTransaction`, `isEDCBCA`, `respCodeBCA` | Direferensikan sebagai DLL oleh BlankOperations, Triggers, InteractionDefaults | 🔎 |

## 5. Custom POS screen — BlankOperations

Entry: `BlankOperations.BlankOperation(...)` → `switch (operationInfo.OperationId)`. Daftar ID: [architecture.md §5.4](architecture.md#54-blank-operations--servicesblankoperationsblankoperationscs).

| Class | Namespace | File | Fungsi | Status |
|---|---|---|---|---|
| `BlankOperations` | `MDRP.BlankOperations` | `Services/BlankOperations/BlankOperations.cs` | Dispatcher blank operation + banyak helper (`checkB2bCust`, `checkDiscPayment`, `TestAuto`, …) | ✅ (switch) |
| `frmAddNoOrder` | `MDRP.BlankOperations` | `Services/BlankOperations/frmAddNoOrder.cs` | Input no. order → `exec CP_UpdateInsertCPOrder` | 🔎 |
| `frmShowRetailTrx` | `MDRP.BlankOperations` | `Services/BlankOperations/frmShowRetailTrx.cs` | Tampilkan transaksi (op `2`) | 🔎 |
| `CP_DailyOnHand` | `MDRP.BlankOperations` | `Services/BlankOperations/CP_DailyOnHand.cs` | Daily on hand (op `14`) | 🔎 |
| `MainFormCheckStock` | `MDRP.BlankOperations.CheckStockForm` | `Services/BlankOperations/CheckStockForm/MainFormCheckStock.cs` | Cek stok (op `24`) via `GetStockAX%`, `GetItemAPI` | 🔎 |
| `MainFormPrintLabel`, `RawPrinterHelper` | `MDRP.BlankOperations.CP_PrintLabel` | `Services/BlankOperations/CP_PrintLabel/PrintLabel.cs` | Print label harga (op `26`, juga dari `PostLogon`) | 🔎 |
| `PricingSimulator` | `MDRP.BlankOperations.CPPricingSimulator` | `Services/BlankOperations/CPPricingSimulator/PricingSimulator.cs` | Simulasi harga (op `108`) | 🔎 |
| `CP_PromoDiscNew` (+ popup) | `MDRP.BlankOperations.CP_PROMODISCNEW` | `Services/BlankOperations/CP_PROMODISCNEW/CP_PromoDiscNew.cs` | Promo discount baru (op `PromoDiscNew`), tabel `CPPROMODISCOUNT*` | 🔎 |
| `CPGrabOrder` | `MDRP.BlankOperations` | `Services/BlankOperations/CPGrabOrder.cs` | Order GrabMart, `exec CP_UpdateInsertCPOrder` | 🔎 |
| `BlibliOrderList` | `MDRP.BlankOperations.CPIBLIBLIORDERS` | `Services/BlankOperations/CPIBLIBLIORDERS/BlibliOrderList.cs` | Daftar order Blibli | 🔎 |
| `CPIZone` | `MDRP.BlankOperations` | `Services/BlankOperations/CP_IZone/CPIZone.cs` | iZone | ⚠️ |
| `CPPLNPrabayar` | `MDRP.BlankOperations.IZone.PLN` | `Services/BlankOperations/CP_IZone/PLN/CPPLNPrabayar.cs` | PLN prabayar (token) | 🔎 |
| `CPPLNPascabayar` | `MDRP.BlankOperations.CP_IZone.PLN` | `Services/BlankOperations/CP_IZone/PLN/CPPLNPascabayar.cs` | PLN pascabayar, RTS `getItemList`, API `InquiryTransaction` | 🔎 |
| `CPRedeemEZ`, `CPCheckBalanceEZ` | `MDRP.BlankOperations` | `Services/BlankOperations/CPRedeemEZ.cs`, `CPCheckBalanceEZ.cs` | Ezeelink redeem / cek saldo | ⚠️ |
| `CPStressTest` | `MDRP.BlankOperations` | `Services/BlankOperations/CPStressTest.cs` | Test (op `90`) | ⚠️ |

## 6. Service lain (EOD, Sales Order, PO, Customer, Loyalty)

| Class | Namespace | File | Fungsi | Status |
|---|---|---|---|---|
| `EOD`, `BatchCalculation`, `BatchPrinting` | `MDRP.EOD` | `Services/EOD/EOD.cs`, `BatchCalculation.cs`, `BatchPrinting.cs` | Shift/batch; `BatchCalculation` pakai `CPNEWPAYMENTPOS`, `CPAMBILTUNAI`, RTS invoice, API `GetAmountCashOut` | 🔎 |
| `CPBatchForm`, `CPCloseShiftUser` | `MDRP.EOD` | `Services/EOD/CPBatchForm.cs`, `CPCloseShiftUser.cs` | Form custom batch/close shift | ⚠️ |
| `SalesOrder` | `MDRP.SalesOrder` | `Services/SalesOrder/SalesOrder.cs` + `WinFormsTouch/` | Customer order; RTS `postPackingSlip`, `postSalesInvoice`, `postSalesPayment`, `postSettlePayment` | 🔎 |
| `PurchaseOrderReceiving`, `frmPurchaseOrderReceiving` | `MDRP.PurchaseOrderReceiving` | `Services/PurchaseOrderReceiving/` (juga salinan di `PurchaseOrderReceiving/`) | Terima PO/TO; RTS `getDataDocumentBuffer*`, API `GetStatusPOTO`/`UpdateStatusPOTO` | 🔎 |
| `frmPurchaseOrderReceiptSearch` | `MDRP.PurchaseOrderReceiving.WinFormsTouch` | `PurchaseOrderReceiving/WinFormsTouch/frmPurchaseOrderReceiptSearch.cs` | Cari PO/TO; method `*Old` pakai `CPConnection` | 🔎 |
| `frmNewCustomer` | `MDRP.Customer.WinFormsTouch` | `Services/Customer/WinFormsTouch/frmNewCustomer.cs` | Customer baru → `exec CP_InsertNewCustomer` | 🔎 |
| `LoyaltyHelper` | `MDRP.Loyalty` | `Loyalty/LoyaltyHelper.cs` | `exec CP_UpdateLoyaltyCard` | 🔎 |
| `Printing`, `FormModulation` | `MDRP.Printing` | `Services/Printing/Printing.cs`, `FormModulation.cs` | Cetak struk; baca tabel CP payment/promo, RTS `getDPP2025Status` | 🔎 |
| `Rounding` | `MDRP.RoundingService` | `Services/Rounding/Rounding.cs` | Rounding, tabel `CPROUNDINGRULESTABLE` | 🔎 |
| `CashDrawer` | `MDRP.Services` | `Services/Peripherals/CashDrawer.cs` | Cash drawer via SerialPort | 🔎 |

## 7. Database access & logging (pola, bukan class khusus)

| Komponen | Lokasi | Catatan | Status |
|---|---|---|---|
| Koneksi store DB | `ApplicationSettings.Database.LocalConnection` | Dipakai di semua project custom; SQL inline + parameter | ✅ |
| Stored procedure | `frmAddNoOrder`, `CPGrabOrder`, `frmNewCustomer`, `LoyaltyHelper` | `exec CP_*` di command text | ✅ |
| RTS | `Application.TransactionServices.InvokeExtension(...)` | Daftar method: integration-map.md §2 | ✅ |
| Logging | `LSRetailPosis.ApplicationLog.Log`, `ApplicationExceptionHandler.HandleException`, `APIFunction.LogErrorToEventViewer` | Tidak ada file log custom | ✅ |
| Pesan user | `frmMessage` + `POSFormsManager.ShowPOSForm`, `MessageBox.Show` | | ✅ |

## Belum terpetakan

- Isi project service standar SDK yang tidak dikustomisasi berat: Affiliation, Barcode, Card, CashChanger, CCTV, Charges, CreditMemo, Currency, CustomField, Dialog, Dimension, Discount, EFT, GiftCard, Infocodes, Item, LogOn, Price, RFID, StockCount, TaskRecorder, Tax, TenderRestriction, TimeRegistration, fiscal printer (Russia).
- `Services/BlankOperationCashierSales`, `Services/RetailStoreInventoryService`, sisa form di `Services/BlankOperations` (`CPLove*`, `CPVoucherCode`, `CPWeightBarcode`, `CPSyncPriceForm`, `CPNotification`, `CPShowJournal`, `frmItemSearch`, dll.).
- Isi `CPPayGopay/` selain `frmPayCustomerAccount`; isi `GME_Custom` secara detail; seluruh `POS EDC BCA Full Source/` dan `Backup/`.
- Blank operation ID `88`–`107` (kecuali `100`, `108`).
