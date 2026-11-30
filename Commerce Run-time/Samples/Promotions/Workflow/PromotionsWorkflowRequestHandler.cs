/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Extensions.Promotions.Workflow
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Extensions.Promotions.Data;
    using Extensions.Promotions.Service;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow;

    /// <summary>
    /// Encapsulates the workflow to retrieve and manipulate promotions data.
    /// </summary>
    public class PromotionsWorkflowRequestHandler : WorkflowRequestHandler<GetPromotionsRequest, GetPromotionsResponse>
    {
        /// <summary>
        /// Gets the supported request types.
        /// </summary>
        public override IEnumerable<Type> SupportedRequestTypes
        {
            get
            {
                yield return typeof(GetPromotionsRequest);
            }
        }

        /// <summary>
        /// Executes the workflow to get the promotions.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        protected override GetPromotionsResponse Process(GetPromotionsRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            var serviceRequest = new GetPromotionsServiceRequest();
            
            List<PromotionDetails> response = new List<PromotionDetails>();
            List<ChannelPromotionsSummarizedData> summarizedResponse = new List<ChannelPromotionsSummarizedData>();
            serviceRequest.CatalogId = request.CatalogId;

            foreach (PeriodicDiscountOfferType discount in Enum.GetValues(typeof(PeriodicDiscountOfferType)))
            {
                serviceRequest.PromotionType = discount;
                var service = this.Context.Runtime.Execute<GetPromotionsServiceResponse>(serviceRequest, this.Context);
                if (service == null)
                {
                    continue;
                }

                var promotions = service.Promotions;
                if (request.HasPromotionData)
                {
                    summarizedResponse.AddRange(PromotionsHelper.ConvertToSummarizedData(promotions, discount));
                }
                else
                {
                    response.AddRange(promotions);
                }
            }

            if (request.HasPromotionData)
            {
                var summarizedResult = from s in summarizedResponse
                                       orderby s.DiscountName
                                       select s;

                return new GetPromotionsResponse(summarizedResult);
            }
            else
            {
                var result = from s in response
                             orderby s.DiscountName
                             select s;

                return new GetPromotionsResponse(result);
            }
        }
    }
}