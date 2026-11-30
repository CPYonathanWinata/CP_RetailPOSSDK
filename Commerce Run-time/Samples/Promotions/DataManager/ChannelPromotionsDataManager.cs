/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Extensions.Promotions.Data
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Diagnostics.CodeAnalysis;
    using Microsoft.Dynamics.Commerce.Runtime;
    using Microsoft.Dynamics.Commerce.Runtime.Data;

    /// <summary>
    /// Encapsulates data access promotion information.
    /// </summary>
    public sealed class ChannelPromotionsDataManager : DatabaseAccessor
    {
        // Stored Procedures being used by the Service
        private const string GetMultiBuyPromotionsSprocName     = "GETCHANNELMULTIBUYPROMOTIONS";
        private const string GetMixAndMatchPromotionsSprocName  = "GETCHANNELMIXNMATCHPROMOTIONS";
        private const string GetDiscountPromotionsSprocName     = "GETCHANNELDISCOUNTPROMOTIONS";
        private const string GetPriceAdjPromotionsSprocName     = "GETCHANNELPRICEADJPROMOTIONS";

        /// <summary>
        /// Initializes a new instance of the <see cref="ChannelPromotionsDataManager"/> class.
        /// </summary>
        /// <param name="context">Context of this request.</param>
        public ChannelPromotionsDataManager(RequestContext context)
            : base(DataStoreManager.DataStores[DataStoreType.Database], context)
        {
        }

        /// <summary>
        /// Get all the multi buy promotions for the specified catalog.
        /// </summary>
        /// <param name="catalog">The catalog identifier.</param>
        /// <returns>All Multi Buy Promotions.</returns>
        [SuppressMessage("Microsoft.Naming", "CA1704:IdentifiersShouldBeSpelledCorrectly", MessageId = "Multi", Justification = "MultiBuy is domain terminology.")]
        public ReadOnlyCollection<PromotionDetails> GetMultiBuyPromotions(long catalog)
        {
            ParameterSet parameters = new ParameterSet();
            parameters["@channelId"] = this.ChannelId;
            parameters["@catalogId"] = catalog;

            // FYI, the following code returns data that should come a stored procedure.  It is hard-coded in this sample just for illustration.
            var promotions = new List<PromotionDetails>();
            promotions.Add(new PromotionDetails()
            {
                OfferId = "MultipleBuyOffer1", 
                DiscountName = "Buy 2 and get 40% off.",
                DiscountAmount = 40,
                DiscountMethod = 0, /* MultipleBuy */
                MinimumQuantity = 2,
                ItemId = "ItemId1",
            });

            promotions.Add(new PromotionDetails()
            {
                OfferId = "MultipleBuyOffer2",
                DiscountName = "Buy 2 and get 30% off.",
                DiscountAmount = 30,
                DiscountMethod = 0, /* MultipleBuy */
                MinimumQuantity = 2,
                ItemId = "ItemId2",
            });

            var dataReturnedFromQuery = new ReadOnlyCollection<PromotionDetails>(promotions);
            return dataReturnedFromQuery;
        }

        /// <summary>
        /// Get the mix and match promotions for the specified catalog.
        /// </summary>
        /// <param name="catalog">The catalog identifier.</param>
        /// <returns>All Mix And Match Promotions.</returns>
        public ReadOnlyCollection<PromotionDetails> GetMixAndMatchPromotions(long catalog)
        {
            ParameterSet parameters = new ParameterSet();
            parameters["@channelId"] = this.ChannelId;
            parameters["@catalogId"] = catalog;

            // FYI, the following code returns data that should come a stored procedure.  It is hard-coded in this sample just for illustration.
            var promotions = new List<PromotionDetails>();
            promotions.Add(new PromotionDetails()
            {
                OfferId = "MixAndMatchOffer1",
                DiscountName = "MixAndMatchOffer1.",
                DiscountAmount = 40,
                DiscountMethod = 1, /* MixAndMatch */
                MinimumQuantity = 2,
                ItemId = "ItemId3",
            });

            promotions.Add(new PromotionDetails()
            {
                OfferId = "MixAndMatchOffer2",
                DiscountName = "MixAndMatchOffer2.",
                DiscountAmount = 30,
                DiscountMethod = 2, /* MixAndMatch */
                MinimumQuantity = 2,
                ItemId = "ItemId4",
            });

            var dataReturnedFromQuery = new ReadOnlyCollection<PromotionDetails>(promotions);
            return dataReturnedFromQuery;
        }

        /// <summary>
        /// Get all the discount promotions for the specified catalog.
        /// </summary>
        /// <param name="catalog">The catalog identifier.</param>
        /// <returns>All Discount Promotions.</returns>
        public ReadOnlyCollection<PromotionDetails> GetDiscountPromotions(long catalog)
        {
            ParameterSet parameters = new ParameterSet();
            parameters["@channelId"] = this.ChannelId;
            parameters["@catalogId"] = catalog;

            // FYI, the following code returns data that should come a stored procedure.  It is hard-coded in this sample just for illustration.
            var promotions = new List<PromotionDetails>();
            promotions.Add(new PromotionDetails()
            {
                OfferId = "DiscountOffer1",
                DiscountName = "DiscountOffer1",
                DiscountAmount = 20,
                DiscountMethod = 2, /* Offer */
                MinimumQuantity = 1,
                ItemId = "ItemId5",
            });

            promotions.Add(new PromotionDetails()
            {
                OfferId = "DiscountOffer2",
                DiscountName = "DiscountOffer2",
                DiscountAmount = 25,
                DiscountMethod = 2, /* Offer */
                MinimumQuantity = 2,
                ItemId = "ItemId6",
            });

            var dataReturnedFromQuery = new ReadOnlyCollection<PromotionDetails>(promotions);
            return dataReturnedFromQuery;
        }

        /// <summary>
        /// Get the price adjustment promotions for the specified catalog.
        /// </summary>
        /// <param name="catalog">The catalog identifier.</param>
        /// <returns>All Price Adjustment Promotions.</returns>
        public ReadOnlyCollection<PromotionDetails> GetPriceAdjustmentPromotions(long catalog)
        {
            ParameterSet parameters = new ParameterSet();
            parameters["@channelId"] = this.ChannelId;
            parameters["@catalogId"] = catalog;

            // FYI, the following code returns data that should come a stored procedure.  It is hard-coded in this sample just for illustration.
            var promotions = new List<PromotionDetails>();
            promotions.Add(new PromotionDetails()
            {
                OfferId = "PromotionOffer1",
                DiscountName = "PromotionOffer1",
                DiscountAmount = 20,
                DiscountMethod = 2, /* Promotion */
                MinimumQuantity = 1,
                ItemId = "ItemId7",
            });

            promotions.Add(new PromotionDetails()
            {
                OfferId = "PromotionOffer2",
                DiscountName = "PromotionOffer2",
                DiscountAmount = 25,
                DiscountMethod = 2, /* Promotion */
                MinimumQuantity = 2,
                ItemId = "ItemId8",
            });

            var dataReturnedFromQuery = new ReadOnlyCollection<PromotionDetails>(promotions);
            return dataReturnedFromQuery;
        }
    }
}