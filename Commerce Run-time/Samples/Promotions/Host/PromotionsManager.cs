/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Extensions.Promotions.Host
{
    using System.Collections.ObjectModel;
    using Extensions.Promotions.Data;
    using Extensions.Promotions.Workflow;
    using Microsoft.Dynamics.Commerce.Runtime;

    /// <summary>
    /// Encapsulates functionality related to promotion management.
    /// </summary>
    public sealed class PromotionsManager
    {
        private readonly CommerceRuntime runtime;

        /// <summary>
        /// Prevents a default instance of the <see cref="PromotionsManager"/> class from being created.
        /// </summary>
        private PromotionsManager()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PromotionsManager"/> class.
        /// </summary>
        /// <param name="runtime">The runtime.</param>
        private PromotionsManager(CommerceRuntime runtime)
        {
            this.runtime = runtime;
        }

        /// <summary>
        /// Creates a new instance of the <see cref="PromotionsManager"/> class.
        /// </summary>
        /// <param name="runtime">The runtime.</param>
        /// <returns>
        /// A new instance of the <see cref="PromotionsManager"/> class.
        /// </returns>
        public static PromotionsManager Create(CommerceRuntime runtime)
        {
            return new PromotionsManager(runtime);
        }

        /// <summary>
        /// Gets the promotions.
        /// </summary>
        /// <returns>
        /// The collection of promotion details.
        /// </returns>
        public ReadOnlyCollection<PromotionDetails> GetPromotions()
        {
            return this.GetPromotions(0);
        }

        /// <summary>
        /// Gets the promotions for the specified catalog.
        /// </summary>
        /// <param name="catalogId">The catalog identifier.</param>
        /// <returns>
        /// The collection of promotion details.
        /// </returns>
        public ReadOnlyCollection<PromotionDetails> GetPromotions(long catalogId)
        {
            var request = new GetPromotionsRequest
            {
                CatalogId = catalogId,
            };

            var response = this.runtime.Execute<GetPromotionsResponse>(request, null);
            return response.Promotions;
        }

        /// <summary>
        /// Gets the summarized promotions.
        /// </summary>
        /// <returns>
        /// The collection of summarized data.
        /// </returns>
        public ReadOnlyCollection<ChannelPromotionsSummarizedData> GetSummarizedPromotions()
        {
            return this.GetSummarizedPromotions(0);
        }

        /// <summary>
        /// Gets the summarized promotions for the specified catalog.
        /// </summary>
        /// <param name="catalogId">The catalog identifier.</param>
        /// <returns>
        /// The collection of summarized data.
        /// </returns>
        public ReadOnlyCollection<ChannelPromotionsSummarizedData> GetSummarizedPromotions(long catalogId)
        {
            var request = new GetPromotionsRequest
            {
                CatalogId = catalogId,
                HasPromotionData = true,
            };

            var response = this.runtime.Execute<GetPromotionsResponse>(request, null);
            return response.SummarizedPromotions;
        }
    }
}