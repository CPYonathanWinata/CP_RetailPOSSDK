/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Workflow
{
    using DataModel;
    using Messages;
    using Services.Messages;

    /// <summary>
    /// Handles workflow for searching journal transactions.
    /// </summary>
    public sealed class GetOrderHistoryRequestHandler : WorkflowRequestHandler<GetOrderHistoryRequest, GetOrderHistoryResponse>
    {
        /// <summary>
        /// Executes the workflow to fetch the order history.
        /// </summary>
        /// <param name="request">Instance of <see cref="GetOrderHistoryRequest"/>.</param>
        /// <returns>Instance of <see cref="GetOrderHistoryResponse"/>.</returns>
        protected override GetOrderHistoryResponse Process(GetOrderHistoryRequest request)
        {
            ThrowIf.Null(request, "request");
            
            this.Context.GetCheckAccessRetailOperationAction().Invoke(DataModel.RetailOperation.CustomerTransactions);

            // Get the transactions.
            var serviceRequest = new GetOrderHistoryServiceRequest(
                request.CustomerAccountNumber,
                request.QueryResultSettings);

            var serviceResponse = this.Context.Execute<GetOrderHistoryServiceResponse>(serviceRequest);
            return new GetOrderHistoryResponse(serviceResponse.Orders);
        }
    }
}
