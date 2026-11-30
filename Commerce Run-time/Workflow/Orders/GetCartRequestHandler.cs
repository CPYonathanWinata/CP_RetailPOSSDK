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
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataServices.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Notifications;
    using Microsoft.Dynamics.Retail.Diagnostics;

    /// <summary>
    /// Gets the shopping cart specified by cart id and optionally calculates the totals on the cart.
    /// </summary>
    /// <remarks>Upon calculating the totals, the cart is saved to the database.</remarks>
    public sealed class GetCartRequestHandler : WorkflowRequestHandler<GetCartRequest, GetCartResponse>
    {
        /// <summary>
        /// Gets the shopping cart specified by cart identifier and optionally calculates the totals on the cart.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><see cref="GetCartResponse"/> object containing the shopping cart or a new one if the flag to create is set and no cart was found.</returns>
        protected override GetCartResponse Process(GetCartRequest request)
        {
            ThrowIf.Null(request, "request");

            IEnumerable<SalesTransaction> salesTransactions = null;

            IList<DataValidationFailure> populateProductFailures = null;

            if (request.IsActive)
            {
                if (string.IsNullOrEmpty(request.CustomerAccountNumber))
                {
                    throw new NotSupportedException("Retrieving the latest cart for an anonymous customer is not supported.");
                }
                else
                {
                    // Get latest cart for specific customer
                    salesTransactions = CartWorkflowHelper.LoadSalesTransactionsByCustomer(this.Context, request.CustomerAccountNumber, removeUnassortedProductLines: true, populateProductFailures: out populateProductFailures);
                }
            }
            else if (request.IsSuspended)
            {
                salesTransactions = CartWorkflowHelper.LoadSuspendedSalesTransactions(this.Context);
            }
            else
            {
                if (string.IsNullOrEmpty(request.CartId) && string.IsNullOrEmpty(request.CustomerAccountNumber))
                {
                    throw new NotSupportedException("Retrieving all anonymous carts is not supported.");
                }
                else if (!string.IsNullOrWhiteSpace(request.CartId))
                {
                    SalesTransactionDataManager dataManager = new SalesTransactionDataManager(request.RequestContext);

                    SalesTransaction transaction = dataManager.GetTransactionByIdAndRemoveDiscontinuedProducts(request.CartId, new ColumnSet(), out populateProductFailures);

                    if (transaction != null)
                    {
                        salesTransactions = new SalesTransaction[] { transaction };
                        salesTransactions = CartWorkflowHelper.ApplyCustomerFilter(request.CustomerAccountNumber, request.FilterByCustomer, salesTransactions);
                    }
                }
                else if (!string.IsNullOrEmpty(request.CustomerAccountNumber))
                {
                    salesTransactions = CartWorkflowHelper.LoadSalesTransactionsByCustomer(this.Context, request.CustomerAccountNumber, removeUnassortedProductLines: true, populateProductFailures: out populateProductFailures);
                }
            }

            var carts = new List<Cart>();
            if (salesTransactions != null)
            {
                foreach (SalesTransaction salesTransaction in salesTransactions)
                {
                    this.Context.SetSalesTransaction(salesTransaction);

                    // Calculate totals and saves the sales transaction
                    CartWorkflowHelper.Calculate(this.Context, request.CalculationModes);

                    var cart = CartWorkflowHelper.ConvertToCart(this.Context, this.Context.GetSalesTransaction());
                    carts.Add(cart);
                }
            }

            if (!populateProductFailures.IsNullOrEmpty())
            {
                var notification = new ProductDiscontinuedFromChannelNotification();

                foreach (SalesTransaction salesTransaction in salesTransactions)
                {
                    CartWorkflowHelper.SaveSalesTransaction(this.Context, salesTransaction);
                }

                // Send notification to decide if caller should be notified about discontinued products.
                if (this.Context.Runtime.Notify(this.Context, notification))
                {
                    // Throw exception to notify client that some cart lines were removed from the cart.
                    var innerException = new DataValidationException(
                        DataValidationErrors.DiscontinuedProductsRemovedFromCart,
                        "Some product(s) are discontinued and were removed from the cart. See exception for details.");

                    throw new NotificationException(
                        NotificationErrors.DataValidationError,
                        notification,
                        innerException.Message,
                        innerException);
                }
            }

            return new GetCartResponse(carts.AsReadOnly());
        }
    }
}