/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Extensions.Promotions.Workflow
{
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using Extensions.Promotions.Data;
    using Microsoft.Dynamics.Commerce.Runtime;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    
    /// <summary>
    /// Create the response object for the Workflow.
    /// </summary>
    public class GetPromotionsResponse : Response
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="GetPromotionsResponse"/> class.
        /// </summary>
        /// <param name="promotions">The summarized promotions.</param>
        public GetPromotionsResponse(IEnumerable<ChannelPromotionsSummarizedData> promotions)
        {
            this.SummarizedPromotions = promotions.AsReadOnly();
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="GetPromotionsResponse"/> class.
        /// </summary>
        /// <param name="promotions">The promotions.</param>
        public GetPromotionsResponse(IEnumerable<PromotionDetails> promotions)
        {
            this.Promotions = promotions.AsReadOnly();
        }

        /// <summary>
        /// Gets all the summarized channel promotions.
        /// </summary>
        public ReadOnlyCollection<ChannelPromotionsSummarizedData> SummarizedPromotions { get; private set; }
        
        /// <summary>
        /// Gets non-summarized channel promotions.
        /// </summary>
        public ReadOnlyCollection<PromotionDetails> Promotions { get; private set; }
    }
}