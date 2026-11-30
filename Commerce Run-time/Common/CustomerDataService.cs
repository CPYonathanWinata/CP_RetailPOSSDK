/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.DataServices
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
    /// Customer data services that contains methods to retrieve the customer information from underlying data storage.
    /// </summary>
    public class CustomerDataService : IRequestHandler
    {
        /// <summary>
        /// Gets the collection of supported request types by this handler.
        /// </summary>
        public IEnumerable<Type> SupportedRequestTypes
        {
            get
            {
                yield return typeof(GetAddressDataRequest);
                yield return typeof(GetAddressesDataRequest);
                yield return typeof(GetCustomerGroupsDataRequest);
                yield return typeof(GetCustomerWithPartyNumberDataRequest);
                yield return typeof(ProcessCustomerImagesDataRequest);
                yield return typeof(GetOrderHistoryDataRequest);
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
            
            if (requestedType == typeof(GetAddressDataRequest))
            {
                response = GetAddress((GetAddressDataRequest)request);
            }
            else if (requestedType == typeof(GetAddressesDataRequest))
            {
                response = GetAddresses((GetAddressesDataRequest)request);
            }
            else if (requestedType == typeof(GetCustomerGroupsDataRequest))
            {
                response = GetCustomerGroups((GetCustomerGroupsDataRequest)request);
            }
            else if (requestedType == typeof(GetCustomerWithPartyNumberDataRequest))
            {
                response = GetCustomerFromGlobalCustomer((GetCustomerWithPartyNumberDataRequest)request);
            }
            else if (requestedType == typeof(ProcessCustomerImagesDataRequest))
            {
                response = ProcessCustomerImages((ProcessCustomerImagesDataRequest)request);
            }
            else if (requestedType == typeof(GetOrderHistoryDataRequest))
            {
                response = GetOrderHistory((GetOrderHistoryDataRequest)request);
            }
            else
            {
                throw new NotSupportedException(string.Format("Request '{0}' is not supported.", request.GetType()));
            }

            return response;
        }
        
        /// <summary>
        /// Gets the customer data manager instance.
        /// </summary>
        /// <param name="context">The request context.</param>
        /// <returns>An instance of <see cref="CustomerDataManager"/></returns>
        private static CustomerDataManager GetDataManagerInstance(RequestContext context)
        {
            return new CustomerDataManager(context);
        }

        /// <summary>
        /// Gets all addresses that meet the supplied criteria.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static EntityDataServiceResponse<Address> GetAddresses(GetAddressesDataRequest request)
        {
            CustomerDataManager dataManager = GetDataManagerInstance(request.RequestContext);
            ReadOnlyCollection<Address> addresses = dataManager.GetAddresses(request.AddressRecordIds).AsReadOnly();

            return new EntityDataServiceResponse<Address>(addresses);
        }

        /// <summary>
        /// Gets a single address that meets the supplied criteria.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static SingleEntityDataServiceResponse<Address> GetAddress(GetAddressDataRequest request)
        {
            CustomerDataManager dataManager = GetDataManagerInstance(request.RequestContext);
            Address address = dataManager.GetAddress(request.RecordId, request.CustomerRecordId, request.ColumnSet);

            return new SingleEntityDataServiceResponse<Address>(address);
        }
        
        /// <summary>
        /// Gets the customer groups from retail store.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static EntityDataServiceResponse<CustomerGroup> GetCustomerGroups(GetCustomerGroupsDataRequest request)
        {
            CustomerDataManager dataManager = GetDataManagerInstance(request.RequestContext);
            ReadOnlyCollection<CustomerGroup> customerGroups = dataManager.GetCustomerGroups(request.QueryResultSettings);

            return new EntityDataServiceResponse<CustomerGroup>(customerGroups);
        }
        
        /// <summary>
        /// Gets an customer initialized with party information.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static SingleEntityDataServiceResponse<Customer> GetCustomerFromGlobalCustomer(GetCustomerWithPartyNumberDataRequest request)
        {
            CustomerDataManager dataManager = GetDataManagerInstance(request.RequestContext);
            Customer customer = dataManager.GetCustomerFromGlobalCustomer(request.PartyNumber);

            return new SingleEntityDataServiceResponse<Customer>(customer);
        }

        /// <summary>
        /// Processes images for customers.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static NullResponse ProcessCustomerImages(ProcessCustomerImagesDataRequest request)
        {
            CustomerDataManager dataManager = GetDataManagerInstance(request.RequestContext);
            dataManager.ProcessCustomerImages(request.Customers);

            return new NullResponse();
        }

        /// <summary>
        /// Gets order history for customers.
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>The data service response.</returns>
        private static EntityDataServiceResponse<SalesOrder> GetOrderHistory(GetOrderHistoryDataRequest request)
        {
            var dataManager = new SalesOrderDataManager(request.RequestContext);
            var orders = dataManager.GetOrderHistory(request.CustomerAccountNumber, request.QueryResultSettings);

            return new EntityDataServiceResponse<SalesOrder>(orders.AsReadOnly());
        }
    }
}