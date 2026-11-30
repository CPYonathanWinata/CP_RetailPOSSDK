/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Workflow
{
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;

    /// <summary>
    /// Pick up at store request handler.
    /// </summary>
    public sealed class CancelOrderRequestHandler : WorkflowRequestHandler<CancelOrderRequest, CancelOrderResponse>
    {
        /// <summary>
        /// Process the request.
        /// </summary>
        /// <param name="request">The request object.</param>
        /// <returns>The response object.</returns>
        protected override CancelOrderResponse Process(CancelOrderRequest request)
        {
            ThrowIf.Null(request, "request");
            ThrowIf.Null(request.CartId, "request.CartId");

            // Get the Sales Transaction
            CustomerOrderWorkflowHelper.PopulateSalesTransaction(this.Context, request.CartId, request.ReceiptEmailAddress);

            // Validate lines
            CustomerOrderWorkflowHelper.ValidateOrderForCancellation(this.Context, this.Context.GetSalesTransaction());

            // Fill in receipt id. Receipt id will be needed if paying with credit memo.
            this.Context.SetSalesTransaction(CustomerOrderWorkflowHelper.FillInReceiptId(this.Context, this.Context.GetSalesTransaction(), request.ReceiptNumberSequence));

            // Handle payments
            this.Context.SetSalesTransaction(CustomerOrderWorkflowHelper.HandlePayments(this.Context, this.Context.GetSalesTransaction(), paymentCard: null, cardTypeId: null));

            // Saves the order (this will cancel the order in the headquarters)
            SalesOrder order = CustomerOrderWorkflowHelper.SaveCustomerOrder(this.Context, this.Context.GetSalesTransaction());

            CartWorkflowHelper.TryDeleteCart(this.Context, this.Context.GetSalesTransaction());

            return new CancelOrderResponse(order);
        }
    }
}