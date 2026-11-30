/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.DataServices.SqlServer.DataServices
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataServices.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow;

    /// <summary>
    /// The data request handler for sales transaction.
    /// </summary>
    public sealed class SalesTransactionDataRequestHandler : IRequestHandler
    {
        /// <summary>
        /// Gets the collection of supported request types by this handler.
        /// </summary>
        public IEnumerable<Type> SupportedRequestTypes
        {
            get
            {
                yield return typeof(SaveSalesTransactionDataRequest);
                yield return typeof(SearchSalesTransactionDataRequest);
                yield return typeof(GetReceiptMaskDataRequest);
                yield return typeof(UpdateReturnQuantitiesDataRequest);
                yield return typeof(PurgeSalesTransactionsDataRequest);
                yield return typeof(GetTenderLinesForSalesOrderDataRequest);
                yield return typeof(GetReceiptLayoutIdDataRequest);
                yield return typeof(GetPrintersDataRequest);
                yield return typeof(GetReceiptInfoDataRequest);
            }
        }

        /// <summary>
        /// Gets the sales transaction to be saved.
        /// </summary>
        /// <param name="request">The request message.</param>
        /// <returns>The response message.</returns>
        public Response Execute(Request request)
        {
            Response response;

            if (request is SaveSalesTransactionDataRequest)
            {
                response = SaveSalesTransaction((SaveSalesTransactionDataRequest)request);
            }
            else if (request is SearchSalesTransactionDataRequest)
            {
                response = SearchSalesTransaction((SearchSalesTransactionDataRequest)request);
            }
            else if (request is UpdateReturnQuantitiesDataRequest)
            {
                response = UpdateReturnQuantities((UpdateReturnQuantitiesDataRequest)request);
            }
            else if (request is GetReceiptMaskDataRequest)
            {
                response = GetReceiptMask((GetReceiptMaskDataRequest)request);
            }
            else if (request is PurgeSalesTransactionsDataRequest)
            {
                response = PurgeSalesTransactions((PurgeSalesTransactionsDataRequest)request);
            }
            else if (request is GetTenderLinesForSalesOrderDataRequest)
            {
                response = GetTenderLinesForSalesOrder((GetTenderLinesForSalesOrderDataRequest)request);
            }
            else if (request is GetReceiptLayoutIdDataRequest)
            {
                response = GetReceiptLayoutId((GetReceiptLayoutIdDataRequest)request);
            }
            else if (request is GetPrintersDataRequest)
            {
                response = GetPrinters((GetPrintersDataRequest)request);
            }
            else if (request is GetReceiptInfoDataRequest)
            {
                response = GetReceiptInfo((GetReceiptInfoDataRequest)request);
            }
            else
            {
                string message = string.Format("Request type '{0}' is not supported", request.GetType().FullName);
                throw new NotSupportedException(message);
            }

            return response;
        }

        private static EntityDataServiceResponse<SalesOrder> SearchSalesTransaction(SearchSalesTransactionDataRequest request)
        {
            // retrieve transactions
            var getSalesTransactionsRequest = new GetSalesTransactionDataRequest(request.SearchCriteria, request.QueryResultSettings);
            EntityDataServiceResponse<SalesOrder> response = request.RequestContext.Runtime.Execute<EntityDataServiceResponse<SalesOrder>>(getSalesTransactionsRequest, request.RequestContext);
            new SalesOrderDataManager(request.RequestContext).FillSalesOrderMembers(response.EntityCollection, true);

            return new EntityDataServiceResponse<SalesOrder>(response.EntityCollection);
        }

        private static NullResponse SaveSalesTransaction(SaveSalesTransactionDataRequest request)
        {
            new SalesOrderDataManager(request.RequestContext).SaveSalesOrder(request.SalesTransaction);
            return new NullResponse();
        }

        private static NullResponse UpdateReturnQuantities(UpdateReturnQuantitiesDataRequest request)
        {
            new SalesOrderDataManager(request.RequestContext).UpdateReturnQuantities(request.SalesLines);
            return new NullResponse();
        }

        private static SingleEntityDataServiceResponse<ReceiptMask> GetReceiptMask(GetReceiptMaskDataRequest request)
        {
            var salesOrderDataManager = new SalesOrderDataManager(request.RequestContext);
            ReceiptMask mask = salesOrderDataManager.GetReceiptMask(request.FunctionalityProfileId, request.ReceiptTransactionType);
            return new SingleEntityDataServiceResponse<ReceiptMask>(mask);
        }

        private static NullResponse PurgeSalesTransactions(PurgeSalesTransactionsDataRequest request)
        {
            var salesOrderDataManager = new SalesOrderDataManager(request.RequestContext);
            salesOrderDataManager.PurgeSalesTransactions(request.ChannelId, request.TerminalId, request.RetentionDays);
            return new NullResponse();
        }

        private static EntityDataServiceResponse<TenderLine> GetTenderLinesForSalesOrder(GetTenderLinesForSalesOrderDataRequest request)
        {
            var salesOrderDataManager = new SalesOrderDataManager(request.RequestContext);
            var tenderLines = salesOrderDataManager.GetTenderLinesForSalesOrder(request.TransactionId, request.QueryResultSettings);
            return new EntityDataServiceResponse<TenderLine>(tenderLines);
        }

        private static SingleEntityDataServiceResponse<string> GetReceiptLayoutId(GetReceiptLayoutIdDataRequest request)
        {
            var salesOrderDataManager = new SalesOrderDataManager(request.RequestContext);
            var receiptLayoutId = salesOrderDataManager.GetReceiptLayoutId(request.ReceiptType, request.ReceiptProfileId, request.QueryResultSettings);
            return new SingleEntityDataServiceResponse<string>(receiptLayoutId);
        }

        private static EntityDataServiceResponse<Printer> GetPrinters(GetPrintersDataRequest request)
        {
            var salesOrderDataManager = new SalesOrderDataManager(request.RequestContext);

            ReadOnlyCollection<Printer> printers = null;
            if (request.ReceiptType != null)
            {
                printers = salesOrderDataManager.GetPrintersByReceiptType(request.TerminalId, request.ReceiptType.GetValueOrDefault(), request.QueryResultSettings);
            }
            else if (request.LayoutId != null)
            {
                printers = salesOrderDataManager.GetPrintersByLayoutId(request.TerminalId, request.LayoutId, request.QueryResultSettings);
            }
            else
            {
                printers = salesOrderDataManager.GetPrintersByTerminal(request.TerminalId, request.QueryResultSettings);
            }

            return new EntityDataServiceResponse<Printer>(printers);
        }

        private static SingleEntityDataServiceResponse<ReceiptInfo> GetReceiptInfo(GetReceiptInfoDataRequest request)
        {
            var salesOrderDataManager = new SalesOrderDataManager(request.RequestContext);
            var receiptInfo = salesOrderDataManager.GetReceiptInfo(request.CopyReceipt, request.LayoutId, request.QueryResultSettings);
            return new SingleEntityDataServiceResponse<ReceiptInfo>(receiptInfo);
        }     
    }
}