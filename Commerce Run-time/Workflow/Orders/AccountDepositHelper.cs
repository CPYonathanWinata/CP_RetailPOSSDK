/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

// --------------------------------------------------------------------------------------------------------------------
// <copyright file="AccountDepositHelper.cs" company="Microsoft Corporation">
// THIS CODE IS MADE AVAILABLE AS IS. MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
// OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
// THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
// NO TECHNICAL SUPPORT IS PROVIDED. YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
// </copyright>
// <summary>
// Customer Account Deposit Helper class.
// </summary>
// --------------------------------------------------------------------------------------------------------------------
namespace Microsoft.Dynamics.Commerce.Runtime.Workflow
{
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;

    /// <summary>
    /// Customer Account Deposit Helper class.
    /// </summary>
    internal static class AccountDepositHelper
    {
        /// <summary>
        /// Validate customer account deposit transactions.
        /// </summary>
        /// <param name="context">Request context.</param>
        /// <param name="salesTransaction">The sales transaction.</param>
        public static void ValidateCustomerAccountDepositTransaction(RequestContext context, SalesTransaction salesTransaction)
        {
            CartType cartType = salesTransaction.CartType;

            // Make sure it is a customer account deposit transaction before applying additional validation
            if (cartType != CartType.AccountDeposit)
            {
                return;
            }

            // Check that the customer account deposit cart does not have any sales lines.
            if (salesTransaction.SalesLines.Any())
            {
                throw new DataValidationException(
                    DataValidationErrors.CustomerAccountDepositMultipleCartLinesNotAllowed,
                    "The customer account deposit request passed has multiple cart lines in cart");
            }

            // Transaction has to have customer id
            if (string.IsNullOrWhiteSpace(salesTransaction.CustomerId))
            {
                throw new DataValidationException(DataValidationErrors.CustomerAccountNumberIsNotSet, "The customer id must be set for account deposit transaction.");
            }

            // Adding cashier (or) manual discounts are not allowed.
            if (salesTransaction.TotalManualDiscountAmount != 0 || salesTransaction.TotalManualDiscountPercentage != 0 || salesTransaction.TotalDiscount != 0)
            {
                throw new DataValidationException(DataValidationErrors.DiscountAmountInvalidated, "The discount is not allowed in account deposit transaction.");
            }

            // Adding any other lines are not allowed, except tender lines.
            if (salesTransaction.IncomeExpenseLines.Any() || salesTransaction.ChargeLines.Any() || salesTransaction.LoyaltyRewardPointLines.Any())
            {
                throw new DataValidationException(DataValidationErrors.CustomerAccountDepositMultipleCartLinesNotAllowed, "The customer account deposit request passed has multiple cart lines in cart.");
            }

            // Only positive deposit is allowed.
            if (salesTransaction.CustomerAccountDepositAmount <= 0)
            {
                throw new DataValidationException(
                    DataValidationErrors.CustomerAccountDepositCannotBeNegative,
                    "The customer account deposit amount must be positive.");
            }
        }

        /// <summary>
        /// Customer account deposit transactions cannot be tendered with the 'On Account' payment method.
        /// </summary>
        /// <param name="context">The context.</param>
        /// <param name="transaction">The transaction.</param>
        /// <param name="tenderLineBase">The tender line.</param>
        public static void ValidateCustomerAccountDepositPaymentRestrictions(RequestContext context, SalesTransaction transaction, TenderLineBase tenderLineBase)
        {
            if (transaction.CartType != CartType.AccountDeposit)
            {
                return;
            }

            var channelDataManager = new ChannelDataManager(context);
            IEnumerable<TenderType> tenderTypes = channelDataManager.GetChannelTenderTypes(
                context.GetPrincipal().ChannelId,
                new QueryResultSettings());
            TenderType tenderType = tenderTypes.Single(t => t.TenderTypeId.Equals(tenderLineBase.TenderTypeId));

            // It should not be allowed to pay with and deposit to the same customer account.
            if (tenderType.OperationType == RetailOperation.PayCustomerAccount &&
                tenderLineBase.CustomerId.Equals(transaction.CustomerId))
            {
                throw new DataValidationException(DataValidationErrors.CannotPayForCustomerAccountDepositWithCustomerAccountPaymentMethod, "Customer account deposit transactions cannot be tendered with the 'On Account' payment method.");
            }
        }
    }
}
