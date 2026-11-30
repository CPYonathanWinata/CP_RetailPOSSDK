/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Services
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using DataServices;
    using DataServices.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Services.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow;
    using Retail.Diagnostics;

    /// <summary>
    /// Represents an implementation of the store operation service.
    /// </summary>
    public class StoreOperationService : IRequestHandler
    {
        /// <summary>
        /// Gets the collection of supported request types by this handler.
        /// </summary>
        public IEnumerable<Type> SupportedRequestTypes
        {
            get
            {
                return new[]
                {
                    typeof(SaveNonSaleTenderServiceRequest),
                    typeof(SaveDropAndDeclareServiceRequest),
                    typeof(GetNonSaleTenderServiceRequest),
                    typeof(SearchJournalTransactionsServiceRequest)
                };
            }
        }

        /// <summary>
        /// Executes the specified service request.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        public Response Execute(Request request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            Type requestType = request.GetType();
            Response response;

            if (requestType == typeof(SaveNonSaleTenderServiceRequest))
            {
                response = SaveNonSaleTenderTransactions((SaveNonSaleTenderServiceRequest)request);
            }
            else if (requestType == typeof(GetNonSaleTenderServiceRequest))
            {
                response = GetNonSaleTenderTransactions((GetNonSaleTenderServiceRequest)request);
            }
            else if (requestType == typeof(SaveDropAndDeclareServiceRequest))
            {
                response = SaveDropAndDeclareTransactions((SaveDropAndDeclareServiceRequest)request);
            }
            else if (requestType == typeof(SearchJournalTransactionsServiceRequest))
            {
                response = SearchJournalTransactions((SearchJournalTransactionsServiceRequest)request);
            }
            else
            {
                throw new NotSupportedException(string.Format("Request '{0}' is not supported.", request.GetType()));
            }

            return response;
        }

        /// <summary>
        /// Invoke the method to save non sale tender type transactions.
        /// </summary>
        /// <param name="request">Request for non sale tender transactions.</param>
        /// <returns>Returns the non sale tender transactions.</returns>
        private static SaveNonSaleTenderServiceResponse SaveNonSaleTenderTransactions(SaveNonSaleTenderServiceRequest request)
        {
            StoreOperationServiceHelper.ValidateRetailOperationPermission(request);

            var nonSaleTenderDataManager = new NonSaleTenderOperationDataManager(request.RequestContext);

            NonSalesTransaction tenderTransaction = StoreOperationServiceHelper.ConvertToNonSalesTenderTransaction(request.RequestContext, request);

            nonSaleTenderDataManager.Save(tenderTransaction);

            return new SaveNonSaleTenderServiceResponse(tenderTransaction);
        }

        /// <summary>
        /// Invoke the method to save drop and declare transactions.
        /// </summary>
        /// <param name="request">Request context.</param>
        /// <returns>Returns response for save drop and declare.</returns>
        private static SaveDropAndDeclareServiceResponse SaveDropAndDeclareTransactions(SaveDropAndDeclareServiceRequest request)
        {
            StoreOperationServiceHelper.ValidateRetailOperationPermission(request);
            StoreOperationServiceHelper.ValidateTenderDeclarationCountingDifference(request);

            var tenderDropAndDeclareDataManager = new TenderDropAndDeclareDataManager(request.RequestContext);

            DropAndDeclareTransaction tenderDropAndDeclare = StoreOperationServiceHelper.ConvertTenderDropAndDeclareTransaction(request);
            
            tenderDropAndDeclareDataManager.Save(tenderDropAndDeclare);

            return new SaveDropAndDeclareServiceResponse(tenderDropAndDeclare);
        }

        /// <summary>
        /// Invoke the method to get non sale tender transaction list for the given non sale tender type.
        /// </summary>
        /// <param name="request">Request for non sale tender service.</param>
        /// <returns>Returns the response for non sale tender operation get request.</returns>
        private static GetNonSaleTenderServiceResponse GetNonSaleTenderTransactions(GetNonSaleTenderServiceRequest request)
        {
            StoreOperationServiceHelper.ValidateRetailOperationPermission(request);

            var nonSaleTenderDataManager = new NonSaleTenderOperationDataManager(request.RequestContext);

            NonSalesTransaction tenderTransaction = StoreOperationServiceHelper.ConvertToNonSalesTenderTransaction(request.RequestContext, request.ShiftId, request.NonSalesTenderType);

            ReadOnlyCollection<NonSalesTransaction> nonSaleOperationList;

            if (string.IsNullOrWhiteSpace(request.TransactionId))
            {
                nonSaleOperationList = nonSaleTenderDataManager.GetCurrentShiftNonSaleOperations(tenderTransaction);
            }
            else
            {
                nonSaleOperationList = nonSaleTenderDataManager.GetCurrentShiftNonSaleOperations(tenderTransaction, request.TransactionId);
            }

            return new GetNonSaleTenderServiceResponse(nonSaleOperationList);
        }

        /// <summary>
        /// Get transactions using the request criteria.
        /// </summary>
        /// <param name="request">Request containing the criteria used to retrieve transactions.</param>
        /// <returns>SearchJournalTransactionsServiceResponse object.</returns>
        private static SearchJournalTransactionsServiceResponse SearchJournalTransactions(SearchJournalTransactionsServiceRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            NetTracer.Information("TransactionService.SearchJournalTransactions()");

            IEnumerable<Transaction> localTransactions = Enumerable.Empty<Transaction>();
            IEnumerable<Transaction> remoteTransactions = Enumerable.Empty<Transaction>();

            var adjustedSettings = new QueryResultSettings();
            adjustedSettings.Paging.Skip = request.QueryResultSettings.Paging.Skip;
            adjustedSettings.Paging.Top = request.QueryResultSettings.Paging.Top;
            adjustedSettings.Sorting = request.QueryResultSettings.Sorting;

            if (request.Criteria.SearchLocationType == SearchLocation.All &&
                !request.QueryResultSettings.Paging.IsPagingDisabled &&
                request.QueryResultSettings.Paging.Skip > 0)
            {
                adjustedSettings.Paging.Skip = 0;
                adjustedSettings.Paging.Top = request.QueryResultSettings.Paging.Top +
                                              request.QueryResultSettings.Paging.Skip;

                if (adjustedSettings.Paging.Top > PagingInfo.DefaultPageSize)
                {
                    throw new DataValidationException(DataValidationErrors.ValueOutOfRange, "Please refine the search.");
                }
            }

            if (request.Criteria.SearchLocationType.HasFlag(SearchLocation.Local))
            {
                var searchTransactionsDataRequest = new SearchJournalTransactionsDataRequest(
                    request.Criteria,
                    adjustedSettings);
                EntityDataServiceResponse<Transaction> searchJournalTransactions = request.RequestContext.Runtime
                    .Execute<EntityDataServiceResponse<Transaction>>(searchTransactionsDataRequest, request.RequestContext);

                localTransactions = searchJournalTransactions.EntityCollection;
            }

            if (request.Criteria.SearchLocationType.HasFlag(SearchLocation.Remote))
            {
                IRequestHandler transactionServiceHandler = request.RequestContext.Runtime.GetRequestHandler(request.GetType(), ServiceTypes.SalesOrderTransactionService);
                try
                {
                    var remoteSearchRequest = new SearchJournalTransactionsServiceRequest(request.Criteria, adjustedSettings);
                    SearchJournalTransactionsServiceResponse journalTransactionsServiceResponse = request.RequestContext.Execute<SearchJournalTransactionsServiceResponse>(remoteSearchRequest, transactionServiceHandler);
                    remoteTransactions = journalTransactionsServiceResponse.Transactions;
                }
                catch (Exception e)
                {
                    // Throws the exception if search remote is intentional.
                    if (request.Criteria.SearchLocationType == SearchLocation.Remote)
                    {
                        throw;
                    }

                    // Eats the exception since search remote is optional and log the error details as a warning.
                    NetTracer.Warning(e, "Search remote transactions failed.");
                }
            }

            IEnumerable<Transaction> mergedTransactions = MergeJournalTransactions(remoteTransactions, localTransactions);

            // Sorts merged orders.
            if (request.QueryResultSettings.Sorting != null && request.QueryResultSettings.Sorting.IsSpecified)
            {
                mergedTransactions = mergedTransactions.Sort(request.QueryResultSettings.Sorting.GetEnumerator());
            }
            else
            {
                mergedTransactions = mergedTransactions.OrderByDescending(transaction => transaction.CreatedDateTime);
            }

            // Paginates merged orders.
            if (request.QueryResultSettings.Paging != null && request.Criteria.SearchLocationType == SearchLocation.All)
            {
                mergedTransactions = request.QueryResultSettings.Paging.Paginate(mergedTransactions.ToList());
            }

            var response = new SearchJournalTransactionsServiceResponse(mergedTransactions);
            return response;
        }

        /// <summary>
        /// Filter results and retrieve only sales transactions.
        /// </summary>
        /// <param name="remoteTransactions">The remote transactions.</param>
        /// <param name="localTransactions">The local transactions.</param>
        /// <returns>Merged local and remote orders.</returns>
        private static IEnumerable<Transaction> MergeJournalTransactions(IEnumerable<Transaction> remoteTransactions, IEnumerable<Transaction> localTransactions)
        {
            Dictionary<string, Transaction> recordByTransactionId = new Dictionary<string, Transaction>();

            foreach (Transaction record in remoteTransactions)
            {
                // if record does have an id, it is a transaction
                // ignore duplicated transactions id
                if (!string.IsNullOrWhiteSpace(record.Id) && !recordByTransactionId.ContainsKey(record.Id))
                {
                    recordByTransactionId.Add(record.Id, record);
                }
            }

            // local orders are always transactions
            foreach (Transaction record in localTransactions)
            {
                // if we already have record in AX, we take it from there
                if (!recordByTransactionId.ContainsKey(record.Id))
                {
                    recordByTransactionId.Add(record.Id, record);
                }
            }

            return recordByTransactionId.Values;
        }
    }
}
