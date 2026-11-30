/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Workflow
{
    using System.Collections.Generic;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow.Composition;    

    /// <summary>
    /// Retrieves next batch of listing publish statuses.
    /// </summary>
    public sealed class GetNextBatchListingPublishStatusesRequestHandler : WorkflowRequestHandler<GetNextBatchListingPublishStatusesRequest, GetNextBatchListingPublishStatusesResponse>
    {
        /// <summary>
        /// Retrieves next batch of listing publish statuses.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        protected override GetNextBatchListingPublishStatusesResponse Process(GetNextBatchListingPublishStatusesRequest request)
        {
            ThrowIf.Null(request, "request");

            ProductDataManager manager = new ProductDataManager(this.Context);
            IEnumerable<ListingPublishStatus> matches = manager.GetNextBatchListingPublishStatuses(request.ActionStatus, request.LastChannelBatchId, request.QueryResultSettings);

            return new GetNextBatchListingPublishStatusesResponse(matches);
        }
    }
}