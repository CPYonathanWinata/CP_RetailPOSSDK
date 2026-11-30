/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.DataServices.SqlServer
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.IO;
    using System.Xml.Serialization;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataServices.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow;

    /// <summary>
    /// Generic data request handler that sets and retrieves information from the underlying data storage.
    /// </summary>
    public class GenericSqlServerDataRequestHandler : IRequestHandler
    {
        private const string UpsertSprocName = "GENERICUPSERT";

        /// <summary>
        /// Gets the collection of supported request types by this handler.
        /// </summary>
        public IEnumerable<Type> SupportedRequestTypes
        {
            get
            {
                yield return typeof(PerformUpsertDataRequest);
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

            if (requestType == typeof(PerformUpsertDataRequest))
            {
                response = this.PerformUpsert((PerformUpsertDataRequest)request);
            }
            else
            {
                throw new NotSupportedException(string.Format("Request '{0}' is not supported.", request.GetType()));
            }

            return response;
        }

        /// <summary>
        /// Creates or updates any database records corresponding to the provided request's "UpsertData".
        /// </summary>
        /// <param name="request">The data service request.</param>
        /// <returns>A null response object.</returns>
        private Response PerformUpsert(PerformUpsertDataRequest request)
        {
            int returnCode;

            using (SqlServerDatabaseContext databaseContext = new SqlServerDatabaseContext(request.RequestContext))
            {
                ParameterSet sprocInput = new ParameterSet();
                sprocInput.Add("@tableXml", request.UpsertData);
                returnCode = databaseContext.ExecuteStoredProcedureNonQuery(UpsertSprocName, sprocInput);
            }

            if (returnCode != (int)DatabaseErrorCodes.Success)
            {
                throw new StorageException(
                    StorageErrors.CriticalError,
                    returnCode,
                    "Failed to persist the provided XML encoded tables.");
            }

            return new NullResponse();
        }
    }
}
