/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Workflow
{
    using Microsoft.Dynamics.Commerce.Runtime;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Services.Messages;

    /// <summary>
    /// The class to handle SavePickingReceivingCountRequest.
    /// </summary>
    public sealed class SaveTransferOrderRequestHandler : WorkflowRequestHandler<SaveTransferOrderRequest, NullResponse>
    {
        /// <summary>
        /// Processes the GetPurchaseTransferOrdersRequest to save the purchase or transfer orders.
        /// </summary>
        /// <param name="request">The request parameter.</param>
        /// <returns>The SavePickingReceivingCountResponse.</returns>
        protected override NullResponse Process(SaveTransferOrderRequest request)
        {
            ThrowIf.Null(request, "request");

            this.Context.GetCheckAccessRetailOperationAction()(DataModel.RetailOperation.PickingAndReceiving);
            var saveTransferOrderServiceRequest = new SaveTransferOrderServiceRequest(request.Commit, request.TransferOrder);
            this.Context.Execute<SavePurchaseTransferOrderServiceResponse>(saveTransferOrderServiceRequest);
            return new NullResponse();
        }
    }
}