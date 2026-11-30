/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Extensions.Promotions.Workflow
{
    using Microsoft.Dynamics.Commerce.Runtime.Messages;

    /// <summary>
    /// Request Object for the PromotionsWorkFlowRequestHandler class.
    /// </summary>
    public class GetPromotionsRequest : Request
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="GetPromotionsRequest"/> class.
        /// </summary>
        public GetPromotionsRequest()
        {
        }

        /// <summary>
        /// Gets or sets the catalog identifier.
        /// </summary>
        public long CatalogId { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to get the summarized data set.
        /// </summary>
        public bool HasPromotionData { get; set; }
    }
}