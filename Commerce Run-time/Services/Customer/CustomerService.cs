/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CustomerService.cs" company="Microsoft Corporation">
// THIS CODE IS MADE AVAILABLE AS IS. MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
// OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
// THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
// NO TECHNICAL SUPPORT IS PROVIDED. YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
// </copyright>
// <summary>
// Customer service class.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace Microsoft.Dynamics.Commerce.Runtime.Services
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using Microsoft.Dynamics.Commerce.Runtime;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataServices.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Services.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow;
    using Microsoft.Dynamics.Retail.Diagnostics;

    /// <summary>
    /// Customer Service class.
    /// </summary>
    public class CustomerService : IRequestHandler
    {
        /// <summary>
        /// Enumeration of Customer operations used in the Customer Service.
        /// </summary>
        private enum CustomerOperations
        {
            UpdateCustomer = 0,
            CreateCustomerInAX,
            CreateCustomerInCRT,
            CreateAddressInAX,
            UpdateCustomerInAX,
            UpdateCustomerInCRT,
            UpdateAddressInAX,
            DeactivateAddressInAX,
            SendAccountActivationReqest,
            CompleteAccountActivationRequest
        }

        /// <summary>
        /// Gets the collection of supported request types by this handler.
        /// </summary>
        public IEnumerable<Type> SupportedRequestTypes
        {
            get
            {
                return new[]
                {
                    typeof(SaveCustomerServiceRequest),
                    typeof(GetCustomersServiceRequest),
                    typeof(CustomersSearchServiceRequest),
                    typeof(GetCustomerGroupsServiceRequest),
                    typeof(SaveCustomerAccountActivationServiceRequest),
                    typeof(ValidateAccountActivationRequestServiceRequest),
                    typeof(GetCustomerBalanceServiceRequest),
                    typeof(GetOrderHistoryServiceRequest),
                };
            }
        }

        /// <summary>
        /// Executes the service request.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>
        /// The response.
        /// </returns>
        public Response Execute(Request request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            Type requestedType = request.GetType();

            if (requestedType == typeof(SaveCustomerServiceRequest))
            {
                return SaveCustomer((SaveCustomerServiceRequest)request);
            }

            if (requestedType == typeof(GetCustomersServiceRequest))
            {
                return GetCustomers((GetCustomersServiceRequest)request);
            }

            if (requestedType == typeof(CustomersSearchServiceRequest))
            {
                return SearchCustomers((CustomersSearchServiceRequest)request);
            }

            if (requestedType == typeof(GetCustomerGroupsServiceRequest))
            {
                return GetCustomerGroups((GetCustomerGroupsServiceRequest)request);
            }

            if (requestedType == typeof(SaveCustomerAccountActivationServiceRequest))
            {
                SaveCustomerAccountActivationServiceRequest saveAccountActivationRequest = (SaveCustomerAccountActivationServiceRequest)request;

                if (saveAccountActivationRequest.Status == 0)
                {
                    return SaveAccountActivationRequest(saveAccountActivationRequest);
                }
                else
                {
                    return CompleteAccountActivationRequest(saveAccountActivationRequest);
                }
            }

            if (requestedType == typeof(ValidateAccountActivationRequestServiceRequest))
            {
                return ValidateAccountActivationRequest((ValidateAccountActivationRequestServiceRequest)request);
            }

            if (requestedType == typeof(GetCustomerBalanceServiceRequest))
            {
                return GetBalance((GetCustomerBalanceServiceRequest)request);
            }

            if (requestedType == typeof(GetOrderHistoryServiceRequest))
            {
                return GetOrderHistory((GetOrderHistoryServiceRequest)request);
            }

            throw new NotSupportedException(string.Format("Request '{0}' is not supported.", request.GetType()));
        }

        /// <summary>
        /// Get customers using the request criteria.
        /// </summary>
        /// <param name="request">Request containing the criteria to retrieve customers for.</param>
        /// <returns>GetCustomersServiceResponse object.</returns>
        /// <remarks>Calling this method with empty criteria (e.g. empty account number or no record id) will lead to performance issues. 
        /// Please use instead SearchCustomers method.
        /// </remarks>
        private static GetCustomersServiceResponse GetCustomers(GetCustomersServiceRequest request)
        {
            ValidateRequest(request);

            var dataServiceRequest = new GetCustomersDataRequest(request.RecordId, request.CustomerAccountNumber, request.PartyRecordId, request.CustomerPartyNumber, request.QueryResultSettings);
            EntityDataServiceResponse<Customer> dataServiceResponse = request.RequestContext.Execute<EntityDataServiceResponse<Customer>>(dataServiceRequest);

            if (dataServiceResponse.EntityCollection.IsNullOrEmpty())
            {
                // If the customer cannot be found, try retrieving them from AX and searching again.
                CustomerService.SaveRemoteCustomer(request.CustomerAccountNumber, request.RequestContext);
                dataServiceResponse = request.RequestContext.Execute<EntityDataServiceResponse<Customer>>(dataServiceRequest);
            }

            var response = new GetCustomersServiceResponse(dataServiceResponse.EntityCollection);
            return response;
        }

        /// <summary>
        /// Get a customer from headquarters by account number and persist them into the local database.
        /// This function does nothing if remote customer search is not enabled in Functionality Profile
        /// or account number is null or whitespace.
        /// </summary>
        /// <param name="accountNumber">The account number of the customer to retrieve.</param>
        /// <param name="context">The request context to execute the request within.</param>
        private static void SaveRemoteCustomer(string accountNumber, RequestContext context)
        {
            if (string.IsNullOrWhiteSpace(accountNumber))
            {
                return;
            }

            var deviceConfigurationRequest = new GetDeviceConfigurationDataServiceRequest(context.GetOrgUnit().OrgUnitNumber, context.GetTerminal().TerminalId);
            var deviceConfigurationResponse = context.Execute<SingleEntityDataServiceResponse<DeviceConfiguration>>(deviceConfigurationRequest);

            // If we've enable remote customer search, try using its endpoints to retrieve the customer from AX.
            if (deviceConfigurationResponse.Entity != null &&
                (deviceConfigurationResponse.Entity.AllowedCustomerSearchLocations == SearchLocation.Remote ||
                deviceConfigurationResponse.Entity.AllowedCustomerSearchLocations == SearchLocation.All))
            {
                var customerDataRequest = new GetCustomerTablesRealtimeRequest(accountNumber);
                var customerDataResponse = context.Execute<GetCustomerTablesServiceResponse>(customerDataRequest);

                var createOrUpdatePartyRequest = new PerformUpsertDataRequest(customerDataResponse.CustomerTables);
                context.Execute<NullResponse>(createOrUpdatePartyRequest);
            }
        }

        /// <summary>
        /// Get customers using the request criteria.
        /// </summary>
        /// <param name="request">Request containing the criteria to retrieve customers for.</param>
        /// <returns>CustomersSearchServiceResponse object.</returns>
        private static CustomersSearchServiceResponse SearchCustomers(CustomersSearchServiceRequest request)
        {
            ValidateRequest(request);

            ReadOnlyCollection<GlobalCustomer> customers;

            if (!string.IsNullOrWhiteSpace(request.Criteria.Keyword))
            {
                switch (request.Criteria.SearchLocation)
                {
                    case SearchLocation.All:
                        throw new NotSupportedException("Search location type 'All' is not supported.");
                    case SearchLocation.Remote:
                        customers = SearchCustomersRemote(request);
                        break;
                    case SearchLocation.Local:
                        customers = SearchCustomersLocal(request);
                        break;
                    default:
                        throw new NotSupportedException("Only search location types 'Remote' and 'Local' are supported.");
                }
            }
            else
            {
                throw new NotSupportedException("Please provide keywords to search.");
            }

            var response = new CustomersSearchServiceResponse(customers);
            return response;
        }

        private static ReadOnlyCollection<GlobalCustomer> SearchCustomersLocal(CustomersSearchServiceRequest request)
        {
            var dataServiceRequest = new SearchCustomersDataRequest(
                    request.Criteria.Keyword,
                    request.Criteria.SearchOnlyCurrentCompany,
                    request.QueryResultSettings);

            EntityDataServiceResponse<GlobalCustomer> dataServiceResponse = request.RequestContext.Execute<EntityDataServiceResponse<GlobalCustomer>>(dataServiceRequest);
            return dataServiceResponse.EntityCollection;
        }

        private static ReadOnlyCollection<GlobalCustomer> SearchCustomersRemote(CustomersSearchServiceRequest request)
        {
            var remoteSearhRequest = new RemoteCustomerSearchRealtimeRequest(request.QueryResultSettings, request.Criteria);

            CustomersSearchServiceResponse remoteSearchResponse = request.RequestContext.Execute<CustomersSearchServiceResponse>(remoteSearhRequest);
            return remoteSearchResponse.Customers;
        }

        /// <summary>
        /// Gets the collection of customer group from customer group table.
        /// </summary>
        /// <param name="request">Request containing the service context.</param>
        /// <returns>Returns the customer groups.</returns>
        private static GetCustomerGroupsServiceResponse GetCustomerGroups(GetCustomerGroupsServiceRequest request)
        {
            var dataServiceRequest = new GetCustomerGroupsDataRequest(request.QueryResultSettings);
            EntityDataServiceResponse<CustomerGroup> dataServiceResponse = request.RequestContext.Execute<EntityDataServiceResponse<CustomerGroup>>(dataServiceRequest);
            return new GetCustomerGroupsServiceResponse(dataServiceResponse.EntityCollection);
        }

        /// <summary>
        /// Save the requested customer.
        /// </summary>
        /// <param name="request">Request contains the customer to save.</param>
        /// <returns>The response.</returns>
        private static SaveCustomerServiceResponse SaveCustomer(SaveCustomerServiceRequest request)
        {
            Customer customer;

            if (request.CustomerToSave.RecordId > 0)
            {
                customer = UpdateCustomer(request);
            }
            else
            {
                customer = CreateCustomer(request, request.RequestContext);
            }

            var response = new SaveCustomerServiceResponse(customer);

            return response;
        }

        /// <summary>
        /// Create a new customer record.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="context">The request context.</param>
        /// <returns>The customer record created.</returns>
        private static Customer CreateCustomer(SaveCustomerServiceRequest request, RequestContext context)
        {
            ValidateRequest(request);

            long storeId = GetStoreIdFromChannelConfiguration(context);

            Customer customer;
            if (string.IsNullOrWhiteSpace(request.CustomerToSave.NewCustomerPartyNumber))
            {
                customer = request.CustomerToSave;

                var getCustomerdataServiceRequest = new GetCustomerDataRequest(GetDefaultCustomerAccountNumberFromChannelProperties(context));
                SingleEntityDataServiceResponse<Customer> getCustomerdataServiceResponse = context.Execute<SingleEntityDataServiceResponse<Customer>>(getCustomerdataServiceRequest);
                Customer defaultAxCustomer = getCustomerdataServiceResponse.Entity;

                // if there is no default customer specified we can't set the defaults 
                if (defaultAxCustomer != null)
                {
                    customer.CustomerGroup = string.IsNullOrWhiteSpace(customer.CustomerGroup) ? defaultAxCustomer.CustomerGroup : customer.CustomerGroup;
                    customer.CurrencyCode = string.IsNullOrWhiteSpace(customer.CurrencyCode) ? defaultAxCustomer.CurrencyCode : customer.CurrencyCode;
                }

                // save customer in AX
                ExecutionHandler(
                     delegate
                     {
                         var newCustomerRequest = new NewCustomerServiceRequest(customer, storeId);
                         IRequestHandler transactionServiceRequestHandler = context.Runtime.GetRequestHandler(newCustomerRequest.GetType(), ServiceTypes.CustomerTransactionService);
                         SaveCustomerServiceResponse newCustomerResponse = context.Execute<SaveCustomerServiceResponse>(newCustomerRequest, transactionServiceRequestHandler);
                         customer = newCustomerResponse.UpdatedCustomer;
                     },
                     CustomerOperations.CreateCustomerInAX.ToString());

                // No need to save the address in AX since it was created already by the newCustomer call.

                // save customer and addresses in CRT
                ExecutionHandler(
                    delegate
                    {
                        var saveCustomerDataServiceRequest = new CreateOrUpdateCustomerDataRequest(customer);
                        SingleEntityDataServiceResponse<Customer> saveCustomerDataServiceResponse = context.Runtime.Execute<SingleEntityDataServiceResponse<Customer>>(saveCustomerDataServiceRequest, request.RequestContext);
                        customer = saveCustomerDataServiceResponse.Entity;
                    },
                    CustomerOperations.CreateCustomerInCRT.ToString());
            }
            else
            {
                // Refresh customerData so that the party specific fields are filled
                var getInitCustomerDataServiceRequest = new GetCustomerWithPartyNumberDataRequest(request.CustomerToSave.NewCustomerPartyNumber);
                SingleEntityDataServiceResponse<Customer> getInitCustomerDataServiceResponse = context.Runtime.Execute<SingleEntityDataServiceResponse<Customer>>(getInitCustomerDataServiceRequest, request.RequestContext);

                // If the customer is from a remote search, persist their party information locally before continuing
                if (getInitCustomerDataServiceResponse.Entity == null)
                {
                    CustomerService.SaveRemoteParty(request.CustomerToSave.NewCustomerPartyNumber, request.RequestContext);
                    
                    // Search for the customer's party again
                    getInitCustomerDataServiceResponse = context.Runtime.Execute<SingleEntityDataServiceResponse<Customer>>(getInitCustomerDataServiceRequest, request.RequestContext);
                }

                customer = getInitCustomerDataServiceResponse.Entity;

                // save customer in AX
                ExecutionHandler(
                     delegate
                     {
                         var newCustomerFromDirectoryPartyServiceRequest = new NewCustomerFromDirectoryPartyServiceRequest(customer, storeId);
                         IRequestHandler transactionServiceRequestHandler = context.Runtime.GetRequestHandler(newCustomerFromDirectoryPartyServiceRequest.GetType(), ServiceTypes.CustomerTransactionService);
                         SaveCustomerServiceResponse saveCustomerServiceResponse = context.Runtime.Execute<SaveCustomerServiceResponse>(newCustomerFromDirectoryPartyServiceRequest, request.RequestContext, transactionServiceRequestHandler);
                         customer = saveCustomerServiceResponse.UpdatedCustomer;
                     },
                     CustomerOperations.CreateCustomerInAX.ToString());

                // save customer and addresses in CRT
                ExecutionHandler(
                    delegate
                    {
                        var saveCustomerDataServiceRequest = new CreateOrUpdateCustomerDataRequest(customer);
                        SingleEntityDataServiceResponse<Customer> saveCustomerDataServiceResponse = context.Runtime.Execute<SingleEntityDataServiceResponse<Customer>>(saveCustomerDataServiceRequest, request.RequestContext);
                        customer = saveCustomerDataServiceResponse.Entity;
                    },
                    CustomerOperations.CreateCustomerInCRT.ToString());
            }

            var getCustomerDataRequest = new GetCustomerDataRequest(customer.AccountNumber);
            SingleEntityDataServiceResponse<Customer> getCustomerDataResponse = context.Runtime.Execute<SingleEntityDataServiceResponse<Customer>>(getCustomerDataRequest, request.RequestContext);
            customer = getCustomerDataResponse.Entity;

            return customer;
        }

        /// <summary>
        /// Get a party from headquarters by party number and persist them into the local database.
        /// This function does nothing if remote customer search is not enabled in Functionality Profile
        /// or party number is null or whitespace.
        /// </summary>
        /// <param name="partyNumber">The party number of the party to retrieve.</param>
        /// <param name="context">The request context to execute the request within.</param>
        private static void SaveRemoteParty(string partyNumber, RequestContext context)
        {
            if (string.IsNullOrWhiteSpace(partyNumber))
            {
                return;
            }

            var deviceConfigurationRequest = new GetDeviceConfigurationDataServiceRequest(context.GetOrgUnit().OrgUnitNumber, context.GetTerminal().TerminalId);
            var deviceConfigurationResponse = context.Execute<SingleEntityDataServiceResponse<DeviceConfiguration>>(deviceConfigurationRequest);

            // If we've enable remote customer search, try using its endpoints to retrieve the party from AX.
            if (deviceConfigurationResponse.Entity != null &&
                (deviceConfigurationResponse.Entity.AllowedCustomerSearchLocations == SearchLocation.Remote ||
                deviceConfigurationResponse.Entity.AllowedCustomerSearchLocations == SearchLocation.All))
            {
                var remotePartyDownloadRequest = new GetCustomerPartyTablesRealtimeRequest(partyNumber);
                var remotePartyDownloadResponse = context.Execute<GetCustomerPartyTablesServiceResponse>(remotePartyDownloadRequest);

                var createOrUpdatePartyRequest = new PerformUpsertDataRequest(remotePartyDownloadResponse.PartyTables);
                context.Execute<NullResponse>(createOrUpdatePartyRequest);
            }
        }

        /// <summary>
        /// Updates the customer.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>Updated customer record.</returns>
        private static Customer UpdateCustomer(SaveCustomerServiceRequest request)
        {
            ValidateRequest(request);

            Customer customer;

            // Create customer in current company if the customer is from 3rd party company
            if (string.IsNullOrEmpty(request.CustomerToSave.AccountNumber) && !string.IsNullOrEmpty(request.CustomerToSave.NewCustomerPartyNumber))
            {
                customer = CustomerService.CreateCustomer(request, request.RequestContext);
            }

            // get original copy of customer
            var getCustomerdataServiceRequest = new GetCustomerDataRequest(request.CustomerToSave.AccountNumber);
            SingleEntityDataServiceResponse<Customer> getCustomerdataServiceResponse = request.RequestContext.Execute<SingleEntityDataServiceResponse<Customer>>(getCustomerdataServiceRequest);
            Customer databaseStoredCustomer = getCustomerdataServiceResponse.Entity;

            if (databaseStoredCustomer == null)
            {
                throw new DataValidationException(DataValidationErrors.CustomerNotFound, "Customer {0} not found", request.CustomerToSave.RecordId);
            }

            // make sure that the the recordid of the customer retrieved matches the customer record id in the request.
            // this prevents a request from updating the wrong record
            if (databaseStoredCustomer.RecordId != request.CustomerToSave.RecordId)
            {
                throw new DataValidationException(DataValidationErrors.IdMismatch, "Customer RecordId {0} in request does not match the Customer RecordId retrieved from the Channel Db {1} using AccountNumber {2} as the lookup", request.CustomerToSave.RecordId, databaseStoredCustomer.RecordId, request.CustomerToSave.AccountNumber);
            }

            // merge with CRT customer
            customer = DataModelExtensions.MergeDatabaseCustomerIntoInputCustomer(request.CustomerToSave, databaseStoredCustomer);

            ExecutionHandler(
                delegate
                {
                    // update customer in AX
                    var updateCustomerServiceRequest = new SaveCustomerServiceRequest(customer);
                    IRequestHandler transactionServiceRequestHandler = request.RequestContext.Runtime.GetRequestHandler(updateCustomerServiceRequest.GetType(), ServiceTypes.CustomerTransactionService);
                    SaveCustomerServiceResponse updateCustomerServiceResponse = request.RequestContext.Execute<SaveCustomerServiceResponse>(updateCustomerServiceRequest, transactionServiceRequestHandler);
                    customer = updateCustomerServiceResponse.UpdatedCustomer;
                },
                CustomerOperations.UpdateCustomerInAX.ToString());

            // save address in AX
            customer = CustomerService.SaveAddresses(request, customer);

            // save customer and addresses in CRT
            ExecutionHandler(
                delegate
                {
                    var saveCustomerDataServiceRequest = new CreateOrUpdateCustomerDataRequest(customer);
                    SingleEntityDataServiceResponse<Customer> saveCustomerDataServiceResponse = request.RequestContext.Execute<SingleEntityDataServiceResponse<Customer>>(saveCustomerDataServiceRequest);
                    customer = saveCustomerDataServiceResponse.Entity;
                },
                CustomerOperations.UpdateCustomerInCRT.ToString());

            return customer;
        }

        /// <summary>
        /// Save customer account activation request to channel database.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        private static Response SaveAccountActivationRequest(SaveCustomerAccountActivationServiceRequest request)
        {
            ValidateRequest(request);

            ExecutionHandler(
                delegate
                {
                    var dataServiceRequest = new SaveCustomerAccountActivationDataRequest(request.EmailAddress, request.ActivationToken);
                    var dataServiceResponse = request.RequestContext.Execute<NullResponse>(dataServiceRequest);
                },
                CustomerOperations.SendAccountActivationReqest.ToString());

            return new NullResponse();
        }

        /// <summary>
        /// Create customer account and update account activation request status to completed.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        private static Response CompleteAccountActivationRequest(SaveCustomerAccountActivationServiceRequest request)
        {
            ExecutionHandler(
                delegate
                {
                    // Validate the request
                    ValidateRequest(request);
                    Customer customer = null;

                    // Try to locate the customer
                    var searchCustomerDataServiceRequest = new SearchCustomersDataRequest(request.EmailAddress, false, new QueryResultSettings());
                    EntityDataServiceResponse<GlobalCustomer> searchCustomerDataServiceResponse = request.RequestContext.Execute<EntityDataServiceResponse<GlobalCustomer>>(searchCustomerDataServiceRequest);
                    GlobalCustomer globalCustomer = searchCustomerDataServiceResponse.EntityCollection.FirstOrDefault();

                    if (string.IsNullOrEmpty(globalCustomer.AccountNumber))
                    {
                        customer = new Customer() { NewCustomerPartyNumber = globalCustomer.PartyNumber };

                        // Create customer in current company
                        SaveCustomerServiceRequest saveCustomerRequest = new SaveCustomerServiceRequest(customer);
                        CreateCustomer(saveCustomerRequest, request.RequestContext);
                    }
                    else
                    {
                        var getCustomerDataRequest = new GetCustomerDataRequest(globalCustomer.AccountNumber);
                        SingleEntityDataServiceResponse<Customer> getCustomerDataResponse = request.RequestContext.Execute<SingleEntityDataServiceResponse<Customer>>(getCustomerDataRequest);
                        customer = getCustomerDataResponse.Entity;
                    }

                    // Update the request status in channel db
                    var completeActivationDataServiceRequest = new CompleteCustomerAccountActivationDataRequest(request.EmailAddress, request.ActivationToken);
                    var completeActivationDataServiceResponse = request.RequestContext.Execute<NullResponse>(completeActivationDataServiceRequest);
                },
                CustomerOperations.CompleteAccountActivationRequest.ToString());

            return new NullResponse();
        }

        /// <summary>
        /// Validate customer account activation request.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        private static Response ValidateAccountActivationRequest(ValidateAccountActivationRequestServiceRequest request)
        {
            ValidateRequest(request);

            var dataServiceRequest = new ValidateAccountActivationDataRequest(request.EmailAddress, request.ActivationToken);
            ValidateAccountActivationDataResponse dataServiceResponse = request.RequestContext.Execute<ValidateAccountActivationDataResponse>(dataServiceRequest);
            if (!dataServiceResponse.IsRequestValid)
            {
                throw new DataValidationException(
                    DataValidationErrors.ObjectNotFound,
                    "Invalid request. Email='{0}'; Activation token='{1}'",
                    request.EmailAddress,
                    request.ActivationToken);
            }

            return new NullResponse();
        }

        /// <summary>
        /// Save the customer addresses.
        /// </summary>
        /// <param name="request">This service request.</param>
        /// <param name="customerData">The customer data.</param>
        /// <returns>The updated customer. </returns>
        private static Customer SaveAddresses(Request request, Customer customerData)
        {
            List<Address> savedAddresses = new List<Address>();

            foreach (Address address in customerData.Addresses)
            {
                Address savedAddress = address;
                if (savedAddress == null)
                {
                    continue;
                }

                if (savedAddress.RecordId == 0)
                {
                    ExecutionHandler(
                        delegate
                        {
                            var createAddressRequest = new CreateAddressServiceRequest(customerData, savedAddress);
                            IRequestHandler transactionServiceRequestHandler = request.RequestContext.Runtime.GetRequestHandler(createAddressRequest.GetType(), ServiceTypes.CustomerTransactionService);
                            CreateAddressServiceResponse createAddressResponse = request.RequestContext.Execute<CreateAddressServiceResponse>(createAddressRequest, transactionServiceRequestHandler);
                            savedAddress = createAddressResponse.Address;
                        },
                        CustomerOperations.CreateAddressInAX.ToString());
                }
                else
                {
                    if (address.Deactivate)
                    {
                        long addressId = savedAddress.RecordId;
                        long customerId = customerData.RecordId;

                        ExecutionHandler(
                            delegate
                            {
                                var deactivateAddressRequest = new DeactivateAddressServiceRequest(addressId, customerId);
                                IRequestHandler transactionServiceRequestHandler = request.RequestContext.Runtime.GetRequestHandler(deactivateAddressRequest.GetType(), ServiceTypes.CustomerTransactionService);
                                request.RequestContext.Execute<NullResponse>(deactivateAddressRequest, transactionServiceRequestHandler);
                            },
                            CustomerOperations.DeactivateAddressInAX.ToString());
                    }
                    else
                    {
                        // Get existing address and validate readonly properties before updating the address.
                        GetAddressDataRequest dataServiceRequest = new GetAddressDataRequest(savedAddress.RecordId, customerData.RecordId, new ColumnSet());
                        Address existingAddress = request.RequestContext.Execute<SingleEntityDataServiceResponse<Address>>(dataServiceRequest).Entity;

                        if (existingAddress != null)
                        {
                            Collection<DataValidationFailure> dataValidationFailures = ReadOnlyAttribute.CheckReadOnlyProperties(existingAddress, savedAddress);

                            if (dataValidationFailures.Count > 0)
                            {
                                throw new DataValidationException(DataValidationErrors.AggregateValidationError, dataValidationFailures, string.Format("Validation failures occurred when verifying address for customer number {0} for update.", customerData.AccountNumber));
                            }
                        }

                        ExecutionHandler(
                            delegate
                            {
                                var updateAddressReqeust = new UpdateAddressServiceRequest(customerData, savedAddress);
                                IRequestHandler transactionServiceRequestHandler = request.RequestContext.Runtime.GetRequestHandler(updateAddressReqeust.GetType(), ServiceTypes.CustomerTransactionService);
                                UpdateAddressServiceResponse updateAddressResponse = request.RequestContext.Execute<UpdateAddressServiceResponse>(updateAddressReqeust, transactionServiceRequestHandler);
                                customerData = updateAddressResponse.Customer;
                                savedAddress = updateAddressResponse.Address;
                            },
                            CustomerOperations.UpdateAddressInAX.ToString());
                    }
                }

                savedAddresses.Add(savedAddress);
            }

            customerData.Addresses = savedAddresses;

            return customerData;
        }

        /// <summary>
        /// Gets the balance.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>A customer balance service response.</returns>
        private static GetCustomerBalanceServiceResponse GetBalance(GetCustomerBalanceServiceRequest request)
        {
            if (!request.SearchLocation.HasFlag(SearchLocation.Remote))
            {
                // Since last transaction that was in sync after P-job (anchor) can be retrieved from TS only, 
                // the required search location has to be either Remote or All.
                throw new DataValidationException(
                    DataValidationErrors.InvalidRequest,
                    "Search location requires Remote flag in order to retrive the PendingTransactionsAnchor.");
            }

            // Get balance from HQ
            var getCustomerBalanceRequest = new GetCustomerBalanceServiceRequest(request.AccountNumber);
            IRequestHandler transactionServiceRequestHandler = request.RequestContext.Runtime.GetRequestHandler(getCustomerBalanceRequest.GetType(), ServiceTypes.CustomerTransactionService);
            GetCustomerBalanceServiceResponse getCustomerBalanceResponse = request.RequestContext.Execute<GetCustomerBalanceServiceResponse>(getCustomerBalanceRequest, transactionServiceRequestHandler);
            CustomerBalances customerBalance = getCustomerBalanceResponse.Balance;

            if (request.SearchLocation.HasFlag(SearchLocation.Local))
            {
                // Fetch pending local balance too
                SalesTransactionDataManager salesDatamanager = new SalesTransactionDataManager(request.RequestContext);

                decimal localNonPostedTransactionAmount = salesDatamanager.GetCustomerLocalPendingBalance(
                    request.AccountNumber,
                    customerBalance.PendingTransactionsAnchor);

                customerBalance.PendingBalance = localNonPostedTransactionAmount;

                if (!string.IsNullOrWhiteSpace(request.InvoiceAccountNumber))
                {
                    decimal localInvoiceNonPostedTransactionAmount = salesDatamanager.GetCustomerLocalPendingBalance(
                        request.InvoiceAccountNumber,
                        customerBalance.PendingTransactionsAnchor);

                    customerBalance.InvoiceAccountPendingBalance = localInvoiceNonPostedTransactionAmount;
                }
            }

            return new GetCustomerBalanceServiceResponse(customerBalance);
        }

        /// <summary>
        /// Get order history for the customer.
        /// </summary>
        /// <param name="request">Request containing the criteria used to retrieve order history.</param>
        /// <returns>GetOrderHistoryServiceResponse object.</returns>
        private static GetOrderHistoryServiceResponse GetOrderHistory(GetOrderHistoryServiceRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            var adjustedSettings = new QueryResultSettings();
            adjustedSettings.Paging.Top = request.QueryResultSettings.Paging.Top;
            adjustedSettings.Paging.Skip = request.QueryResultSettings.Paging.Skip;
            adjustedSettings.Sorting = request.QueryResultSettings.Sorting;

            if (!request.QueryResultSettings.Paging.IsPagingDisabled &&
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

            //// Salesline information can't be provided for all orders when doing a local database fetch. We can only uncomment the following lines after 
            //// new implementation of GetRecentPurchases() is done.
            ////
            ////var searchTransactionsDataRequest = new GetOrderHistoryDataRequest(
            ////  request.CustomerAccountNumber,
            ////  adjustedSettings);
            ////EntityDataServiceResponse<SalesOrder> getOrderHistory = request.RequestContext.Runtime
            ////    .Execute<EntityDataServiceResponse<SalesOrder>>(searchTransactionsDataRequest, request.RequestContext);

            ////IEnumerable<SalesOrder> localOrders = getOrderHistory.EntityCollection;
            IEnumerable<SalesOrder> localOrders = new List<SalesOrder>();

            IRequestHandler transactionServiceHandler = request.RequestContext.Runtime.GetRequestHandler(request.GetType(), ServiceTypes.CustomerTransactionService);
            IEnumerable<SalesOrder> remoteOrders;
            try
            {
                var remoteRequest = new GetOrderHistoryServiceRequest(request.CustomerAccountNumber, request.QueryResultSettings);
                GetOrderHistoryServiceResponse getOrderHistoryServiceResponse = request.RequestContext.Execute<GetOrderHistoryServiceResponse>(remoteRequest, transactionServiceHandler);
                remoteOrders = getOrderHistoryServiceResponse.Orders.ToList();
            }
            catch (Exception e)
            {
                NetTracer.Error(e, "Get remote order history for customer failed.");
                throw;
            }

            IEnumerable<SalesOrder> mergedOrders = CustomerService.MergeOrdersByTransactionId(remoteOrders, localOrders);

            // Sorts merged orders.
            if (request.QueryResultSettings.Sorting != null && request.QueryResultSettings.Sorting.IsSpecified)
            {
                mergedOrders = mergedOrders.Sort(request.QueryResultSettings.Sorting.GetEnumerator());
            }
            else
            {
                mergedOrders = mergedOrders.OrderByDescending(transaction => transaction.OrderPlacedDate);
            }

            // Paginates merged orders.
            if (request.QueryResultSettings.Paging != null)
            {
                mergedOrders = request.QueryResultSettings.Paging.Paginate(mergedOrders.ToList());
            }

            var response = new GetOrderHistoryServiceResponse(mergedOrders);
            return response;
        }

        /// <summary>
        /// Merges remote/local order lists by transaction identifier.
        /// </summary>
        /// <param name="remoteOrders">The remote orders.</param>
        /// <param name="localTransactions">The local orders.</param>
        /// <returns>Merged local and remote orders.</returns>
        private static IEnumerable<SalesOrder> MergeOrdersByTransactionId(IEnumerable<SalesOrder> remoteOrders, IEnumerable<SalesOrder> localTransactions)
        {
            Dictionary<Tuple<string, string>, SalesOrder> recordByTransactionIdOrSalesId = new Dictionary<Tuple<string, string>, SalesOrder>();

            // Honor all remote orders returned from AX.
            foreach (SalesOrder record in remoteOrders)
            {
                // Uses both sales identifier and transaction identifier as order key.
                Tuple<string, string> orderKey = new Tuple<string, string>(record.Id, record.SalesId);

                if (!recordByTransactionIdOrSalesId.ContainsKey(orderKey))
                {
                    recordByTransactionIdOrSalesId.Add(
                        orderKey,
                        record);
                }
            }

            // Add local orders only if they not exist in remote order list.
            foreach (SalesOrder record in localTransactions)
            {
                // if we already have record in AX, we take it from there
                if (recordByTransactionIdOrSalesId.Keys.All(k => k.Item1 != record.Id))
                {
                    Tuple<string, string> orderKey = new Tuple<string, string>(record.Id, record.SalesId);
                    recordByTransactionIdOrSalesId.Add(orderKey, record);
                }
            }

            return recordByTransactionIdOrSalesId.Values;
        }

        #region Helpers

        /// <summary>
        /// Gets the default customer account number from the channel properties.
        /// </summary>
        /// <param name="context">The request context.</param>
        /// <returns>The default customer account number.</returns>
        private static string GetDefaultCustomerAccountNumberFromChannelProperties(RequestContext context)
        {
            ChannelConfiguration channelConfig = context.GetChannelConfiguration();

            if (channelConfig.ChannelType == RetailChannelType.RetailStore)
            {
                return context.GetOrgUnit().DefaultCustomerAccount;
            }

            return new ChannelDataManager(context).GetOnlineChannelById(channelConfig.RecordId, new ColumnSet()).DefaultCustomerAccount;
        }

        /// <summary>
        /// Gets the store identifier from the channel configuration.
        /// </summary>
        /// <param name="context">The request context.</param>
        /// <returns>The store identifier.</returns>
        private static long GetStoreIdFromChannelConfiguration(RequestContext context)
        {
            ChannelDataManager manager = new ChannelDataManager(context);
            return manager.GetCurrentChannelId();
        }

        /// <summary>
        /// Validate the service request.
        /// </summary>
        /// <param name="request">The request.</param>
        private static void ValidateRequest(Request request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            var saveCustomerServiceRequest = request as SaveCustomerServiceRequest;

            if (saveCustomerServiceRequest != null)
            {
                if (saveCustomerServiceRequest.CustomerToSave == null)
                {
                    throw new ArgumentNullException("CustomerToSave");
                }

                // Skip validation when creating customer from existing dirParty
                if (saveCustomerServiceRequest.CustomerToSave.DirectoryPartyRecordId == 0)
                {
                    if (saveCustomerServiceRequest.CustomerToSave.Addresses == null)
                    {
                        throw new ArgumentNullException("Addresses");
                    }

                    // new customer validation
                    if (saveCustomerServiceRequest.CustomerToSave.RecordId == 0)
                    {
                        int isPrimaryCount = 0;

                        // verify there is one and only one address marked as primary
                        foreach (Address address in saveCustomerServiceRequest.CustomerToSave.Addresses)
                        {
                            if (address.IsPrimary)
                            {
                                isPrimaryCount++;
                            }
                        }

                        if (isPrimaryCount > 1)
                        {
                            throw new ArgumentException("There must be only one address marked as Primary");
                        }
                    }
                }
            }

            var accountActivationRequest = request as SaveCustomerAccountActivationServiceRequest;
            if (accountActivationRequest != null && accountActivationRequest.Status != 0)
            {
                var dataServiceRequest = new ValidateAccountActivationDataRequest(accountActivationRequest.EmailAddress, accountActivationRequest.ActivationToken);
                ValidateAccountActivationDataResponse dataServiceResponse = accountActivationRequest.RequestContext.Execute<ValidateAccountActivationDataResponse>(dataServiceRequest);
                if (!dataServiceResponse.IsRequestValid)
                {
                    throw new DataValidationException(DataValidationErrors.ObjectNotFound, "Invalid request. Email='{0}'; Activation token='{1}'", accountActivationRequest.EmailAddress, accountActivationRequest.ActivationToken);
                }
            }
        }

        /// <summary>
        /// Executions the handler.
        /// </summary>
        /// <param name="action">The action.</param>
        /// <param name="operationType">Type of the operation.</param>
        private static void ExecutionHandler(Action action, string operationType)
        {
            try
            {
                action();
                NetTracer.Information("Operation {0} succeeded", operationType);
            }
            catch (Exception e)
            {
                NetTracer.Error(e, "Operation {0} failed", operationType);
                throw;
            }
        }
        #endregion
    }
}
