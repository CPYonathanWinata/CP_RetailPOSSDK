/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Extensions.Promotions.Data
{
    /// <summary>
    /// Stores all the discounts related details for a {Channel, Catalog} pair.
    /// </summary>
    public sealed class ChannelPromotionsSummarizedData
    {
        /// <summary>
        /// Gets or sets the product name to display.
        /// </summary>
        public string ProductName { get; set; }

        /// <summary>
        /// Gets or sets the product offer details to display.
        /// </summary>
        public string ProductOfferDescription { get; set; }

        /// <summary>
        /// Gets or sets the description of the offer associated with the product.
        /// </summary>
        public string ProductPromotionStatement { get; set; }
        
        /// <summary>
        /// Gets or sets the link to the image of the product.
        /// </summary>
        public string ProductImageLink { get; set; }

        /// <summary>
        /// Gets or sets the discount name to display.
        /// </summary>
        public string DiscountName { get; set; }

        /// <summary>
        /// Gets or sets the discount description to display.
        /// </summary>
        public string DiscountDescription { get; set; }

        /// <summary>
        /// Gets or sets the discount disclaimers to display.
        /// </summary>
        public string Disclaimer { get; set; }

        /// <summary>
        /// Gets or sets the offer identifier for the product.
        /// </summary>
        public string OfferId { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether discount codes are required.
        /// </summary>
        public bool IsDiscountCodeRequired { get; set; }

        /// <summary>
        /// Gets or sets the discount codes associated for the product.
        /// </summary>
        public string DiscountCodes { get; set; }
    }
}