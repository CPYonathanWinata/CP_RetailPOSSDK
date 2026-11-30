/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.DataServices.Sqlite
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
    /// Address data service to retrieve address specific data.
    /// </summary>
    public class AddressSqliteDataRequestHandler : IRequestHandler
    {
        /// <summary>
        /// Gets the collection of supported request types by this handler.
        /// </summary>
        public IEnumerable<Type> SupportedRequestTypes
        {
            get
            {
                yield return typeof(GetStateProvincesDataRequest);
                yield return typeof(GetCitiesDataRequest);
                yield return typeof(GetCountiesDataRequest);
                yield return typeof(GetCountryRegionDataRequest);
                yield return typeof(GetDistrictsDataRequest);
                yield return typeof(GetZipPostalCodeDataRequest);
                yield return typeof(GetFromZipPostalCodeDataRequest);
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

            Type requestType = request.GetType();
            Response response;

            if (requestType == typeof(GetCountryRegionDataRequest))
            {
                response = this.GetCountryRegions((GetCountryRegionDataRequest)request);
            }
            else if (requestType == typeof(GetStateProvincesDataRequest))
            {
                response = new NonSupportedServiceResponse();
            }
            else if (requestType == typeof(GetCountiesDataRequest))
            {
                response = new NonSupportedServiceResponse();
            }
            else if (requestType == typeof(GetDistrictsDataRequest))
            {
                response = new NonSupportedServiceResponse();
            }
            else if (requestType == typeof(GetCitiesDataRequest))
            {
                response = new NonSupportedServiceResponse();
            }
            else if (requestType == typeof(GetZipPostalCodeDataRequest))
            {
                response = new NonSupportedServiceResponse();
            }
            else if (requestType == typeof(GetFromZipPostalCodeDataRequest))
            {
                response = new NonSupportedServiceResponse();
            }
            else
            {
                throw new NotSupportedException(string.Format("Request '{0}' is not supported.", request.GetType()));
            }

            return response;
        }

        private GetCountryRegionDataResponse GetCountryRegions(GetCountryRegionDataRequest request)
        {
            var channelDataManager = new ChannelDataManager(request.RequestContext);

            string languageId = request.LanguageId;

            if (string.IsNullOrWhiteSpace(languageId))
            {
                languageId = channelDataManager.GetChannelDefaultLanguageId();
            }

            var addressSqliteDatabase = new AddressSqliteDatabaseAccessor(request.RequestContext);

            Tuple<ReadOnlyCollection<CountryRegionInfo>, ReadOnlyCollection<AddressFormattingInfo>> countryRegions = addressSqliteDatabase.GetCountryRegions(languageId);

            return new GetCountryRegionDataResponse(countryRegions.Item1, countryRegions.Item2);
        }
    }
}
