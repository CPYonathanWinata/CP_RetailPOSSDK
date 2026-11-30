/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Extensions.Promotions.Service
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Extensions.Promotions.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow;

    /// <summary>
    /// Service class responsible for serving promotion requests.
    /// </summary>
    public class ChannelPromotionsService : IRequestHandler
    {
        /// <summary>
        /// Gets the collection of supported request types for this handler.
        /// </summary>
        public IEnumerable<Type> SupportedRequestTypes
        {
            get { yield return typeof(GetPromotionsServiceRequest); }
        }

        /// <summary>
        /// Executes the request.
        /// </summary>
        /// <param name="request">The incoming request message.</param>
        /// <returns>The outgoing response message.</returns>
        public Response Execute(Request request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }
            
            Type reqType = request.GetType();
            Response response = null;
            
            if (reqType == typeof(GetPromotionsServiceRequest))
            {
                var serviceRequest = (GetPromotionsServiceRequest)request;
                if (serviceRequest.PromotionType == PeriodicDiscountOfferType.MultipleBuy)
                {
                    response = GetMultiBuyPromotions(serviceRequest);
                }
                else if (serviceRequest.PromotionType == PeriodicDiscountOfferType.MixAndMatch)
                {
                    response = GetMixAndMatchPromotions(serviceRequest);
                }
                else if (serviceRequest.PromotionType == PeriodicDiscountOfferType.Offer)
                {
                    response = GetDiscountPromotions(serviceRequest);
                }
                else if (serviceRequest.PromotionType == PeriodicDiscountOfferType.Promotion)
                {
                    response = GetPriceAdjPromotions(serviceRequest);
                }
            }
            else
            {
                string message = string.Format(CultureInfo.InvariantCulture, "Request '{0}' is not supported.", reqType);
                throw new NotSupportedException(message);
            }

            return response;
        }

        private static GetPromotionsServiceResponse GetMultiBuyPromotions(GetPromotionsServiceRequest request)
        {
            var dataManager = new ChannelPromotionsDataManager(request.RequestContext);
            var promotions = dataManager.GetMultiBuyPromotions(request.CatalogId);
            return new GetPromotionsServiceResponse(promotions);
        }

        private static GetPromotionsServiceResponse GetMixAndMatchPromotions(GetPromotionsServiceRequest request)
        {
            var dataManager = new ChannelPromotionsDataManager(request.RequestContext);
            var promotions = dataManager.GetMixAndMatchPromotions(request.CatalogId);
            return new GetPromotionsServiceResponse(promotions);
        }

        private static GetPromotionsServiceResponse GetDiscountPromotions(GetPromotionsServiceRequest request)
        {
            var dataManager = new ChannelPromotionsDataManager(request.RequestContext);
            var promotions = dataManager.GetDiscountPromotions(request.CatalogId);
            return new GetPromotionsServiceResponse(promotions);
        }

        private static GetPromotionsServiceResponse GetPriceAdjPromotions(GetPromotionsServiceRequest request)
        {
            var dataManager = new ChannelPromotionsDataManager(request.RequestContext);
            var promotions = dataManager.GetPriceAdjustmentPromotions(request.CatalogId);
            return new GetPromotionsServiceResponse(promotions);
        }
    }
}