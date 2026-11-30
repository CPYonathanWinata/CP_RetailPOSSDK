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
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;

    /// <summary>
    /// Encapsulates some functionality related to promotions.
    /// </summary>
    internal static class PromotionsHelper
    {
        /// <summary>
        /// Iterates through a list of promotions for:
        ///     1. Generating a list of discount codes associated with an Item. This generates duplicate records where the only difference is the discount codes.
        ///     2. Removing above duplicates.
        ///     3. Summarize the Promotion data into English Text for every unique record being considered.
        /// </summary>
        /// <param name="promotionDetails">The collection of promotion details.</param>
        /// <param name="typeOfDiscount">The discount type associated with the promotion details.</param>
        /// <returns>A collection of summarized promotions.</returns>
        public static IEnumerable<ChannelPromotionsSummarizedData> ConvertToSummarizedData(IEnumerable<PromotionDetails> promotionDetails, PeriodicDiscountOfferType typeOfDiscount)
        {
            var returnObject = new List<ChannelPromotionsSummarizedData>();

            var allDiscountOfferNames = promotionDetails
                    .Select(i => new { i.DiscountName })
                    .Distinct();

            foreach (var currentOffer in allDiscountOfferNames)
            {
                var discountLineItems = from s in promotionDetails
                                        where s.DiscountName == currentOffer.DiscountName
                                        orderby s.ItemId
                                        select s;

                var lineItemsAfterPass1 = Pass1ConsolidateDiscountCodes(discountLineItems);
                var lineItemsAfterPass2 = Pass2GenerateSummarizedPromotionStatement(lineItemsAfterPass1, typeOfDiscount);
                var lineItemsAfterPass3 = Pass3GenerateConsolidatedPromotionStatement(lineItemsAfterPass2);
                returnObject.AddRange(lineItemsAfterPass3);
            }

            return returnObject;
        }

        /// <summary>
        /// Consolidate all the discount codes available for a discount and then remove redundant line items.
        /// </summary>
        /// <param name="offerCollection">Contains set of all Line Items for a particular discount Offer.</param>
        /// <returns>A collection of promotion details..</returns>
        private static List<PromotionDetails> Pass1ConsolidateDiscountCodes(IEnumerable<PromotionDetails> offerCollection)
        {
            var returnObject = new List<PromotionDetails>();
            var element = new PromotionDetails();
            var iterator = offerCollection.ToList();

            for (int counter = 0; counter < offerCollection.Count(); counter++)
            {
                element = iterator.ElementAt(counter);
                if (element.IsDiscountCodeRequired)
                {
                    int index = 1;
                    while (counter + index < offerCollection.Count() && iterator.ElementAt(counter + index).ItemId == element.ItemId && iterator.ElementAt(counter + index).IsDiscountCodeRequired == element.IsDiscountCodeRequired)
                    {
                        element.DiscountCode += ", " + iterator.ElementAt(counter + index).DiscountCode;
                        index++;
                    }

                    counter += index;
                }

                returnObject.Add(element);
            }

            return returnObject;
        }

        /// <summary>
        /// Generates a Summarized Promotion Statement for every line item, But its still not usable by the End-User.
        /// </summary>
        /// <param name="offerCollection">Contains set of all Line Items for a particular discount Offer.</param>
        /// <param name="typeOfDiscount">Is it MultiBuy/ Mix-n-Match/ Discount/ Price Adjustment.</param>
        /// <returns>A collection of summarized promotions.</returns>
        private static List<ChannelPromotionsSummarizedData> Pass2GenerateSummarizedPromotionStatement(IEnumerable<PromotionDetails> offerCollection, PeriodicDiscountOfferType typeOfDiscount)
        {
            var returnObject = new List<ChannelPromotionsSummarizedData>();
            ChannelPromotionsSummarizedData element;

            foreach (var lineItem in offerCollection)
            {
                element = new ChannelPromotionsSummarizedData();

                element.OfferId = lineItem.OfferId;
                element.DiscountName = lineItem.DiscountName;
                element.DiscountDescription = lineItem.DiscountDescription;
                element.Disclaimer = lineItem.Disclaimer;

                element.ProductName = lineItem.ProductName;
                element.ProductOfferDescription = lineItem.ProductOfferDescription;
                element.ProductImageLink = lineItem.ProductImageLink;

                element.IsDiscountCodeRequired = lineItem.IsDiscountCodeRequired;
                element.DiscountCodes = lineItem.DiscountCode;

                switch (lineItem.DiscountMethod)
                {
                    case 0: // Percentage Discount
                        if (lineItem.DiscountPercent == 0)
                        {
                            element.ProductPromotionStatement = string.Empty;
                        }
                        else if (lineItem.DiscountPercent == 100)
                        {
                            element.ProductPromotionStatement = "Get " + element.ProductName + " for free";
                        }
                        else
                        {
                            element.ProductPromotionStatement = (typeOfDiscount == PeriodicDiscountOfferType.MultipleBuy) ? "Buy atleast " + Decimal.ToInt32(lineItem.MinimumQuantity) + " and " : String.Empty;
                            element.ProductPromotionStatement += "Get " + decimal.ToInt32(lineItem.DiscountPercent) + "% Off on all " + lineItem.ProductName + "(s)";
                        }

                        break;

                    case 1: // Discount Amount
                        element.ProductPromotionStatement = "Get each " + lineItem.ProductName + " for $" + decimal.Round(lineItem.DiscountAmount, 2, MidpointRounding.AwayFromZero) + " less";
                        break;

                    case 2: // Offer Price
                        element.ProductPromotionStatement = (typeOfDiscount == PeriodicDiscountOfferType.MultipleBuy) ? "Buy atleast " + lineItem.MinimumQuantity + " " : "Buy ";
                        element.ProductPromotionStatement = lineItem.ProductName + "(s) for $" + decimal.Round(lineItem.OfferPrice, 2, MidpointRounding.AwayFromZero) + "each";
                        break;

                    case 3: // Offer Price Inclusive Of Tax
                        bool isDealPrice = ((from s in offerCollection where s.DiscountMethod != 3 select s).Count() == 0) ? true : false;
                        element.ProductPromotionStatement = "Get " + (isDealPrice ? lineItem.DiscountName : lineItem.ProductName) +
                            " for $" + decimal.Round(lineItem.OfferPriceInclusiveOfTax, 2, MidpointRounding.AwayFromZero) + "(Inclusive of Taxes)";
                        break;
                }

                returnObject.Add(element);
            }

            return returnObject;
        }

        /// <summary>
        /// Consolidates and converts the Summarized Promotion Statement to an End-User understandable format.
        /// </summary>
        /// <param name="offers">A set set of all line items for a particular discount Offer.</param>
        /// <returns>A collection of summarized promotions.</returns>
        private static List<ChannelPromotionsSummarizedData> Pass3GenerateConsolidatedPromotionStatement(IEnumerable<ChannelPromotionsSummarizedData> offers)
        {
            var returnObject = new List<ChannelPromotionsSummarizedData>();
            var iterator = offers.ToList();

            string appendText = " when you buy a ";
            string productStatement = string.Empty;
            bool appendFlag = false;

            for (int counter = 0; counter < offers.Count(); counter++)
            {
                if (string.IsNullOrEmpty(iterator.ElementAt(counter).ProductPromotionStatement))
                {
                    appendFlag = true;
                    appendText += ((string.Compare(appendText, " when you buy a ", StringComparison.OrdinalIgnoreCase) == 0) ? string.Empty : " and ") + iterator.ElementAt(counter).ProductName;
                }

                productStatement = string.IsNullOrEmpty(iterator.ElementAt(counter).ProductPromotionStatement) ? productStatement : iterator.ElementAt(counter).ProductPromotionStatement;
            }

            foreach (var lineItem in offers)
            {
                lineItem.ProductPromotionStatement = appendFlag ? productStatement + appendText : lineItem.ProductPromotionStatement;
                returnObject.Add(lineItem);
            }

            return returnObject;
        }
    }
}