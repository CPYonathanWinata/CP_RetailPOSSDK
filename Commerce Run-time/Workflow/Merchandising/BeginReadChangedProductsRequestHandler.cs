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
    using System.Globalization;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;

    /// <summary>
    /// Handles request to begin read changed products.
    /// </summary>
    public class BeginReadChangedProductsRequestHandler : WorkflowRequestHandler<BeginReadChangedProductsRequest, BeginReadChangedProductsResponse>
    {
        /// <summary>
        /// Executes the workflow to retrieve changed products.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        protected override BeginReadChangedProductsResponse Process(BeginReadChangedProductsRequest request)
        {
            long channelId = this.Context.GetPrincipal().ChannelId;
            if (request.SearchCriteria.Context.IsRemoteLookup(channelId))
            {
                string message = string.Format(
                    CultureInfo.InvariantCulture,
                    "The specified context (Channel={0}, Catalog={1}) is not supported when retrieving changed products.",
                    request.SearchCriteria.Context.ChannelId,
                    request.SearchCriteria.Context.CatalogId);

                throw new NotSupportedException(message);
            }

            ProductDataManager manager = new ProductDataManager(this.Context);
            ReadChangedProductsSession session = manager.BeginReadChangedProducts(request.SearchCriteria);

            BeginReadChangedProductsResponse response = new BeginReadChangedProductsResponse(session);
            return response;
        }
    }
}