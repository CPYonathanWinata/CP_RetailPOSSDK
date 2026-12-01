# Database Map

> **[V]** verified in source · **[A]** assumption · **[?]** unknown.
> This map lists tables/procedures **as referenced by C# code**. Relationships are only stated where a join or shared key is visible in code. No schema DDL for custom tables is stored in this repo. **[V]**

## 1. Databases & connections

| Connection | How obtained | Used for |
|---|---|---|
| Store/channel DB (SQL Server) | `LSRetailPosis.Settings.ApplicationSettings.Database.LocalConnection` / `LocalConnectionString` | Almost all custom SQL **[V]** |
| `CPConnection` (SQL Server) | `ConfigurationManager.ConnectionStrings["CPConnection"]` | `PurchaseOrderReceiving` legacy list methods (`ListPOFormatOld`, `ListTOFormatOld`) **[V]**; target DB **[?]** |
| `JBENHL1StoresConnectionString` | `Services/BlankOperations/app.config`, typed DataSet `JBENHL1StoresDataSet` | Designer DataSet **[V]**; runtime use **[?]** |
| MySQL (`CPURLCONFIG`) | `MySqlConnection` built from `APIConfig.xml` | **Legacy** — replaced by HTTP config API; code commented out **[V]** |
| AX (HQ) | Not direct SQL. Via Real-time Service `Application.TransactionServices.InvokeExtension(...)` | See [integration-map.md](integration-map.md#2-ax-real-time-service-rts-extension-methods) **[V]** |

All custom SQL uses inline `SqlCommand` text with `@parameters` (mostly `AddWithValue`). **[V]** Stored procedures are called with `exec ...` inside command text. **[V]**

## 2. Stored procedures (called from code)

| Procedure | Called from | Parameters |
|---|---|---|
| `CP_UpdateInsertCPOrder` | `Services/BlankOperations/frmAddNoOrder.cs`, `Services/BlankOperations/CPGrabOrder.cs`, `Services/Customer/WinFormsTouch/frmNewCustomer.cs` | `@TRANSACTIONID, @NOORDER, @DATEORDER, @NAMEORDER` |
| `CP_InsertNewCustomer` | `Services/Customer/WinFormsTouch/frmNewCustomer.cs` | `@CUSTACCOUNT, @GENDER, @BIRTHDATE, @CUSTTYPE` |
| `CP_UpdateLoyaltyCard` | `Loyalty/LoyaltyHelper.cs` | `@CARDNUMBER` |

Procedure bodies are not in this repo. **[?]**

## 3. Custom tables (CP*)

Schema shown as written in code. Several tables are referenced both with and without a schema prefix. **[V]**

| Table | Schema in code | Main users (folders) | Purpose (from naming/usage) |
|---|---|---|---|
| `CPORDERTABLE` | none / `dbo` | BlankOperations, Printing, TransactionTriggers, PaymentTriggers, InteractionDefaults | Order number/date/name per transaction; joined to `ax.RETAILTRANSACTIONTABLE` on `TRANSACTIONID` in `TransactionTriggers.SaveTransaction` **[V]** |
| `CPNEWPAYMENTPOS`, `CPNEWPAYMENTPOSTMP` | `ax` | TransactionTriggers (`CPNEWPAYMENTPOS()`), EOD, Printing, InteractionDefaults, CPPayGopay | Custom payment records **[A]** |
| `CPAMBILTUNAI`, `CPAMBILTUNAITEMP` | `ax` | same as above | Cash-out ("ambil tunai") **[A]** |
| `CPBANKADM` | `ax` | InteractionDefaults, Printing, TransactionTriggers | Bank admin fee **[A]** (`GetAdmFee`) |
| `CPPILIHBANK` | `ax` | BlankOperations, InteractionDefaults, CPPayGopay | Bank selection **[A]** |
| `CPEPAYMAPPING` | `ax` | BlankOperations, InteractionDefaults | E-payment mapping **[A]** |
| `CPCUSTTENDERMAPTABLE` | `ax` | PaymentTriggers, BlankOperations, CP_PROMODISCNEW, InteractionDefaults | Customer ↔ tender lock (`#region CPLOCKTENDER`) **[V]** |
| `CPCUSTTABLEVOUCHER`, `CPEXTVOUCHERCODETABLE`, `CPEXTVOUCHERCODETMP`, `CPRETAILTRANSACTIONVOUCHER` | `ax` / none | BlankOperations, Payment/Transaction/Item/Customer triggers | Voucher code flow (`CPVOUCHERCODE`) **[V]** |
| `CPEZSELECTEDCUSTOMER`, `CPEZEARN`, `CPEZREDEEM` | `ax` / none | BlankOperations, Printing, TransactionTriggers | Ezeelink loyalty earn/redeem **[V]** |
| `CPITEMONHANDSTATUS` | `ax` / none | APIAccess, BlankOperations, Item/Payment/Customer/Discount triggers, SalesOrder, PO | Item "positive status" (`APIFunction.checkPositiveStatus`) **[V]** |
| `CPINVENTORYONHAND_TEMP` | `ax` / none | BlankOperations, TransactionTriggers | Temp on-hand **[A]** |
| `CPITEMTOPUP`, `CPITEMTOPUPFEE` | `ax` | BlankOperations, Payment/Transaction triggers | Top-up items & fees (BNI TapCash) **[A]** |
| `CPIZONEHISTORY` | `ax` | TransactionTriggers (`inputToIzoneHistory`) | iZone/PLN history **[V]** |
| `CPPROMOCASHBACK` | `ax` | BlankOperations, Printing, Item/Customer/Discount triggers | Cashback promo (`checkDiscPayment`) **[V]** |
| `CPPROMOEDQTY`, `CPPROMOEDQTYDETAIL`, `CPPROMOEDQTYPERSTRUK`, `CPPROMOEDQTYPERSTRUKDETAIL` | `ax` | BlankOperations, ItemTriggers | Qty-limited promo, per item / per receipt **[A]** |
| `CPPROMODISCOUNTHEADER`, `CPPROMODISCOUNTLINE`, `CPPROMODISCOUNTPAYMENTMETHOD` | `ax` | `BlankOperations/CP_PROMODISCNEW`, Operation/Payment triggers | New promo discount ("PromoDiscNew") **[V]** |
| `CPROUNDINGRULESTABLE` | `ax` | APIAccess (`GetRoundedAmount`), Rounding | Custom rounding **[V]** |
| `CPSETTLEMENT` | `ax` | BlankOperations, OperationTriggers | EDC settlement **[A]** |
| `CPRETAILPOSBATCHTABLEEXTEND` | `ax` | EOD | Extends `RETAILPOSBATCHTABLE` **[A]** |
| `CPRETAILTRANSACTIONTABLEEXT` | `ax` | TransactionTriggers (`writeDPPTransExtended`) | DPP/tax extension per transaction **[V]** |
| `CPPOSONLINEORDER`, `CPONLINECHECKERTABLE` | `ax` | EOD, SalesOrder | Online orders **[A]** |
| `CPPACKINGSLIPFLAG` | none / `dbo` | SalesOrder, BlankOperations | Packing slip flag **[A]** |
| `CP_CPCUSTORDERB2BSETUP` | `ax` | APIAccess, OperationTriggers | B2B customer order setup **[V]** |
| `CP_LOYALTYCARDSSIRCLO` | `dbo` | Customer, Printing | Sirclo loyalty cards **[A]** |
| `CP_PURCHRECEIVEEXPLOCALTABLE` | `ax` | Services/PurchaseOrderReceiving | PO expired-date local status **[V]** |
| `CPITEMID_VIEW` | none | PurchaseOrderReceiving | View **[A]** |
| `CPURLCONFIG`, `CPAPIURLQRIS` | MySQL / API payload | ApplicationTriggers, APIAccess | API URL & QRIS config — now delivered as JSON from config API **[V]** |

Custom columns on standard tables: `ax.RETAILTRANSACTIONTABLE.CPNoOrder`, `CPDateOrder`, `CPNameOrder`. **[V]**

**Startup schema check:** `ApplicationTriggers.checkCustomTablesAndFields` gets the expected table/field list from RTS `getListTableFieldPOS` (XML) and verifies them with `APIFunction.DatabaseHelper.CheckExistTable/CheckExistField`. POS exits if anything is missing. **[V]** ⇒ new CP tables likely need to be registered on the AX side too. **[A]**

### Table created outside code (not yet referenced)
- `ax.CP_ITEMKONSINYASITRANS` (TRANSACTIONID, STOREID, WAREHOUSE, ITEMID, QTY, DATAAREAID) + index `IX_CP_ITEMKONSINYASITRANS_TRANSACTIONID`. Created on the dev store DB; script kept outside the repo. Not referenced by any C# yet. **[V]**

## 4. Standard AX/Retail tables read by custom code

Grouped; all reads unless noted. **[V]**

- **Transactions:** `ax.RETAILTRANSACTIONTABLE` (+ UPDATE in `SaveTransaction`), `RETAILTRANSACTIONSALESTRANS`, `RETAILTRANSACTIONPAYMENTTRANS`, `RETAILTRANSACTIONDISCOUNTTRANS`, `RETAILTRANSACTIONTAXTRANS`, `RETAILTRANSACTIONINCOMEEXPENSETRANS`, `RETAILTRANSACTIONFISCALTRANS`, `crt.SALESTRANSACTION` (suspended transactions)
- **Store/channel:** `ax.RETAILCHANNELTABLE`, `RETAILSTORETABLE`, `RETAILSTORETENDERTYPETABLE`, `RETAILSTORETENDERTYPECARDTABLE`, `RETAILTERMINALCOUNTER`, `RETAILPOSBATCHTABLE`, `RETAILFORMLAYOUT`, `RETAILCHANNELPRICEGROUP`
- **Product:** `ECORESPRODUCT`, `ECORESPRODUCTTRANSLATION`, `ECORESPRODUCTCATEGORY`, `ECORESCATEGORY`, dimension tables (`ECORESCOLOR/SIZE/STYLE/CONFIGURATION`, `ECORESPRODUCTMASTER*`), `INVENTTABLE`, `INVENTTABLEMODULE`, `INVENTDIM`, `INVENTDIMCOMBINATION`, `INVENTITEMBARCODE`, `RETAILINVENTTABLE`
- **Price/discount:** `PRICEDISCTABLE` (price agreements, `RELATION = 4` used for item price), `PRICEDISCGROUP`, `RETAILPERIODICDISCOUNT(LINE)`, `RETAILDISCOUNTLINEOFFER`, `RETAILDISCOUNTPRICEGROUP`, `RETAILGROUPMEMBERLINE`, `RETAILPERIODICDISCOUNTSFLATTENED`
- **Tax:** `TAXTABLE`, `TAXDATA`, `TAXGROUPDATA`, `TAXONITEM`
- **Customer/party:** `CUSTTABLE`, `CUSTGROUP`, `DIRPARTYTABLE`, `DIRPARTYLOCATION`, `LOGISTICSPOSTALADDRESS`, `LOGISTICSELECTRONICADDRESS`, `HCMWORKER`
- **Purchasing/transfer:** `PURCHTABLE`, `PURCHLINE`, `INVENTTRANSFERTABLE`, `INVENTTRANSFERLINE`, `INVENTLOCATION`
- **Sales orders:** `SALESTABLE`, `SALESLINE`, `CUSTCONFIRMJOUR/TRANS`, `CUSTPACKINGSLIPJOUR`

Standard-project (`Services/Dimension`, `Item`, `Tax`, `Discount`, …) queries are mostly from the original SDK samples. **[A]**

## 5. Visible relationships (from joins in code only)

```mermaid
erDiagram
    RETAILTRANSACTIONTABLE ||--o| CPORDERTABLE : "TRANSACTIONID (SaveTransaction)"
    PRICEDISCTABLE }o--|| RETAILCHANNELTABLE : "DATAAREAID = INVENTLOCATIONDATAAREAID (findPriceAgreementCustom)"
    PRICEDISCTABLE }o--o| INVENTDIM : "INVENTDIMID"
```

Other relationships are not documented here because they were not verified.
