/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Services.PricingEngine.DiscountData
{
    using System.Collections.Generic;

    /// <summary>
    /// Applied discount application.
    /// </summary>
    public class AppliedDiscountApplication
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AppliedDiscountApplication" /> class.
        /// </summary>
        /// <param name="discountApplication">Discount application.</param>
        /// <param name="value">The value of the discount application.</param>
        /// <param name="appliedQuantities">The applied quantities.</param>
        /// <param name="isDiscountLineGenerated">A value indicating whether the discount lines have been generated.</param>
        internal AppliedDiscountApplication(
            DiscountApplication discountApplication,
            decimal value,
            Dictionary<int, decimal> appliedQuantities,
            bool isDiscountLineGenerated)
            : this(
                discountApplication, 
                value,
                appliedQuantities, 
                decimal.Zero, 
                null, 
                isDiscountLineGenerated)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AppliedDiscountApplication" /> class.
        /// </summary>
        /// <param name="discountApplication">Discount application.</param>
        /// <param name="value">The value of the discount application.</param>
        /// <param name="appliedQuantities">The applied quantities.</param>
        /// <param name="totalAmountForCoveredLines">Total amount for the covered lines.</param>
        /// <param name="itemPrices">Item prices.</param>
        /// <param name="isDiscountLineGenerated">A value indicating whether the discount lines have been generated.</param>
        internal AppliedDiscountApplication(
            DiscountApplication discountApplication,
            decimal value,
            Dictionary<int, decimal> appliedQuantities,
            decimal totalAmountForCoveredLines,
            decimal[] itemPrices,
            bool isDiscountLineGenerated)
        {
            this.DiscountApplication = discountApplication;

            this.Value = value;
            this.TotalAmountForCoveredLines = totalAmountForCoveredLines;
            this.ItemPrices = itemPrices;

            this.ItemGroupIndexToDiscountLineQuantitiesLookup = new Dictionary<int, IList<DiscountLineQuantity>>();
            this.ItemQuantities = new Dictionary<int, decimal>();
            this.ItemQuantities.AddRange(appliedQuantities);

            this.IsDiscountLineGenerated = isDiscountLineGenerated;
        }

        internal DiscountApplication DiscountApplication { get; private set; }

        internal Dictionary<int, decimal> ItemQuantities { get; private set; }

        internal decimal Value { get; private set; }

        internal decimal TotalAmountForCoveredLines { get; private set; }

        internal decimal[] ItemPrices { get; private set; }

        internal IDictionary<int, IList<DiscountLineQuantity>> ItemGroupIndexToDiscountLineQuantitiesLookup { get; set; }

        internal bool IsDiscountLineGenerated { get; private set; }

        internal void AddDiscountLine(int itemGroupIndex, DiscountLineQuantity discountLine)
        {
            if (this.ItemGroupIndexToDiscountLineQuantitiesLookup.ContainsKey(itemGroupIndex))
            {
                this.ItemGroupIndexToDiscountLineQuantitiesLookup[itemGroupIndex].Add(discountLine);
            }
            else
            {
                this.ItemGroupIndexToDiscountLineQuantitiesLookup.Add(itemGroupIndex, new List<DiscountLineQuantity>() { discountLine });
            }
        }

        internal void Apply(DiscountableItemGroup[] discountableItemGroups)
        {
            if (discountableItemGroups == null || discountableItemGroups.Length == 0)
            {
                return;
            }

            foreach (var item in this.ItemGroupIndexToDiscountLineQuantitiesLookup)
            {
                foreach (DiscountLineQuantity line in item.Value)
                {
                    discountableItemGroups[item.Key].AddDiscountLine(line);
                }
            }
        }

        internal void GenerateDiscountLines(DiscountableItemGroup[] discountableItemGroups, PriceContext priceContext)
        {
            if (!this.IsDiscountLineGenerated)
            {
                this.DiscountApplication.Discount.GenerateDiscountLines(this, discountableItemGroups, priceContext);
                this.IsDiscountLineGenerated = true;
            }
        }
    }
}
