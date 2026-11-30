/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Workflow
{
    using System;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Services.Messages;

    /// <summary>
    /// Handles workflow for searching journal transactions.
    /// </summary>
    public sealed class SearchJournalTransactionsRequestHandler : WorkflowRequestHandler<SearchJournalTransactionsRequest, SearchJournalTransactionsResponse>
    {
        /// <summary>
        /// Executes the workflow to fetch the transactions.
        /// </summary>
        /// <param name="request">Instance of <see cref="SearchJournalTransactionsRequest"/>.</param>
        /// <returns>Instance of <see cref="SearchJournalTransactionsResponse"/>.</returns>
        protected override SearchJournalTransactionsResponse Process(SearchJournalTransactionsRequest request)
        {
            ThrowIf.Null(request, "request");

            // Check permissions if trying to get transactions for a customer.
            if (!string.IsNullOrWhiteSpace(request.Criteria.CustomerAccountNumber) ||
                !string.IsNullOrWhiteSpace(request.Criteria.CustomerFirstName) ||
                !string.IsNullOrWhiteSpace(request.Criteria.CustomerLastName))
            {
                this.Context.GetCheckAccessRetailOperationAction().Invoke(DataModel.RetailOperation.CustomerTransactions);
            }

            if (request.Criteria.SearchLocationType == SearchLocation.None)
            {
                request.Criteria.SearchLocationType = SearchLocation.All;
            }

            // Get the transactions.
            var serviceRequest = new SearchJournalTransactionsServiceRequest(
                request.Criteria,
                request.QueryResultSettings);

            var serviceResponse = this.Context.Execute<SearchJournalTransactionsServiceResponse>(serviceRequest);
            return new SearchJournalTransactionsResponse(serviceResponse.Transactions);
        }
    }
}
