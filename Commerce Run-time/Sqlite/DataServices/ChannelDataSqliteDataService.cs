/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.DataServices.Sqlite.Channel
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataServices.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow;

    /// <summary>
    /// Channel data services that contains methods to retrieve the information by calling views.
    /// </summary>
    public class ChannelDataSqliteDataRequestHandler : IRequestHandler
    {
        private const string DeviceViewName = "DEVICESVIEW";
     
        /// <summary>
        /// Gets the collection of supported request types by this handler.
        /// </summary>
        public IEnumerable<Type> SupportedRequestTypes
        {
            get
            {
                yield return typeof(GetDeviceDataServiceRequest);
                yield return typeof(GetChannelCategoryAttributesDataRequest);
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

            if (requestType == typeof(GetDeviceDataServiceRequest))
            {
                response = this.GetDeviceByDeviceId((GetDeviceDataServiceRequest)request);
            }
            else if (requestType == typeof(GetChannelCategoryAttributesDataRequest))
            {
                response = GetChannelCategoryAttributes((GetChannelCategoryAttributesDataRequest)request);
            }
            else
            {
                throw new NotSupportedException(string.Format("Request '{0}' is not supported.", request.GetType()));
            }

            return response;
        }

        /// <summary>
        /// Gets the channel category attributes.
        /// </summary>
        /// <param name="request">The request message.</param>
        /// <returns>The response message.</returns>
        private static EntityDataServiceResponse<ChannelCategoryAttribute> GetChannelCategoryAttributes(GetChannelCategoryAttributesDataRequest request)
        {
            GetChannelCategoryAttributesProcedure getChannelCategoryAttributesProcedure = new GetChannelCategoryAttributesProcedure(request);
            return new EntityDataServiceResponse<ChannelCategoryAttribute>(getChannelCategoryAttributesProcedure.Execute());
        }

        /// <summary>
        /// Gets the device by device identifier.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        private SingleEntityDataServiceResponse<Device> GetDeviceByDeviceId(GetDeviceDataServiceRequest request)
        {
            using (SqliteDatabaseContext databaseContext = new SqliteDatabaseContext(request.RequestContext))
            {   
                var query = new SqlPagedQuery
                {
                    Select = new ColumnSet(),
                    From = DeviceViewName,
                    Where = "DEVICEID = @deviceId",
                    IsQueryByPrimaryKey = true
                };

                query.Parameters["@deviceId"] = request.DeviceNumber;

                string operand = " and ";

                if (request.IsActivatedDeviceOnly)
                {
                    query.Where = string.Format("{0}{1}ACTIVATIONSTATUS = @activationStatus", query.Where, operand);
                    query.Parameters["@activationStatus"] = 1;  // 1 represents Activated status
                }

                Device device = databaseContext.ReadEntity<Device>(query).SingleOrDefault();
                return new SingleEntityDataServiceResponse<Device>(device);
            }
        }

        /// <summary>
        /// Gets the device data manager instance.
        /// </summary>
        /// <param name="context">The context.</param>
        /// <returns>The device data manager.</returns>
        private DeviceDataManager GetDeviceDataManagerInstance(RequestContext context)
        {
            return new DeviceDataManager(context);
        }
    }
}
