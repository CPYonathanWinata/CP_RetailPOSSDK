/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.DataServices.Sqlite.DataServices
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataServices.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow;

    /// <summary>
    /// Customer data requests handler that retrieves the customer information from underlying data storage.
    /// </summary>
    public class CustomerSqliteDataRequestHandler : IRequestHandler
    {
        /// <summary>
        /// Gets the collection of supported request types by this handler.
        /// </summary>
        public IEnumerable<Type> SupportedRequestTypes
        {
            get
            {
                yield return typeof(GetCustomerDataRequest);
                yield return typeof(GetCustomersDataRequest);
                yield return typeof(SearchCustomersDataRequest);
                yield return typeof(GetCustomerLoyaltyCardsDataRequest);
            }
        }

        /// <summary>
        /// Represents the entry point of the request handler.
        /// </summary>
        /// <param name="request">The incoming request message.</param>
        /// <returns>The outgoing response message.</returns>
        public Response Execute(Request request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            Type requestedType = request.GetType();
            Response response;

            if (requestedType == typeof(GetCustomerDataRequest))
            {
                response = GetCustomerByAccountNumber((GetCustomerDataRequest)request);
            }
            else if (requestedType == typeof(GetCustomersDataRequest))
            {
                response = GetCustomers((GetCustomersDataRequest)request);
            }
            else if (requestedType == typeof(SearchCustomersDataRequest))
            {
                response = SearchCustomers((SearchCustomersDataRequest)request);
            }
            else if (requestedType == typeof(GetCustomerLoyaltyCardsDataRequest))
            {
                response = GetCustomerLoyaltyCards((GetCustomerLoyaltyCardsDataRequest)request);
            }
            else
            {
                throw new NotSupportedException(string.Format("Request '{0}' is not supported.", request.GetType().ToString()));
            }

            return response;
        }

        /// <summary>
        /// Gets the customer by account number.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static SingleEntityDataServiceResponse<Customer> GetCustomerByAccountNumber(GetCustomerDataRequest request)
        {
            var procedure = new GetCustomersProcedure(request.RequestContext);
            Customer customer = procedure.GetCustomerByAccountNumber(request.AccountNumber);

            return new SingleEntityDataServiceResponse<Customer>(customer);
        }

        /// <summary>
        /// Gets the customers.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static EntityDataServiceResponse<Customer> GetCustomers(GetCustomersDataRequest request)
        {
            var procedure = new GetCustomersProcedure(request.RequestContext);
            ReadOnlyCollection<Customer> customers = procedure.GetCustomers(request.RecordId, request.AccountNumber, request.DirPartyRecordId, request.PartyNumber, request.QueryResultSettings);

            return new EntityDataServiceResponse<Customer>(customers);
        }

        /// <summary>
        /// Searches the customers with given search conditions.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static EntityDataServiceResponse<GlobalCustomer> SearchCustomers(SearchCustomersDataRequest request)
        {
            var procedure = new SearchCustomersProcedure(request.RequestContext);
            ReadOnlyCollection<GlobalCustomer> globalCustomers = procedure.SearchCustomers(request.Keyword, request.SearchCurrentCompanyOnly, request.QueryResultSettings);

            return new EntityDataServiceResponse<GlobalCustomer>(globalCustomers);
        }

        /// <summary>
        /// Gets customer loyalty cards.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static EntityDataServiceResponse<LoyaltyCard> GetCustomerLoyaltyCards(GetCustomerLoyaltyCardsDataRequest request)
        {
            return new EntityDataServiceResponse<LoyaltyCard>(new ReadOnlyCollection<LoyaltyCard>(new List<LoyaltyCard>()));
        }
    }
}