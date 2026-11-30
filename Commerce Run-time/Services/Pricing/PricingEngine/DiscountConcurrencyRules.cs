/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Services.PricingEngine
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using Microsoft.Dynamics.Commerce.Runtime;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Retail.Diagnostics;

    /// <summary>
    /// This class knows how to take a transaction with possible periodic discounts set on 
    ///  its sales items, and choose which ones should be applied based on their concurrency settings.
    /// </summary>
    internal static class DiscountConcurrencyRules
    {
        /// <summary>
        /// Gets the OfferGroup which is associated to this discount item.
        /// </summary>
        /// <param name="discountItem">Discount line to find offer group for.</param>
        /// <returns>Offer group which the discount line belongs to.</returns>
        private static OfferGroup GetOfferGroup(DiscountLine discountItem)
        {
            return new OfferGroup { OfferId = discountItem.OfferId, DiscountGroup = discountItem.DiscountApplicationGroup };
        }

        /// <summary>
        /// Given a transaction, choose the discounts which should be active on each line
        ///   according to the concurrency rules and add them to the sales items.
        /// </summary>
        /// <param name="transaction">Transaction whose discounts and sales items will be processed.</param>
        public static void ApplyConcurrencyRules(SalesTransaction transaction)
        {
            // Legegy retail discount engine concurrency.
            if (transaction == null)
            {
                throw new ArgumentNullException("transaction");
            }

            // In order to choose the best discount to apply when choosing from multiple we need to know
            //  the effect of the offer on the whole transaction. So we get a list of offers on the transaction
            //  for each type of concurrency, and sort them with largest discounts first.
            IList<OfferGroup> sortedExclusiveOffers;
            IList<OfferGroup> sortedBestPriceOffers;
            IList<OfferGroup> sortedConcurrentOffers;
            GetSortedOfferLists(transaction, out sortedExclusiveOffers, out sortedBestPriceOffers, out sortedConcurrentOffers);

            // Then, starting with exclusive offers, then best price, then compound offers, we find the best that apply.
            //   We keep track of applied offers to given them priority. This ensures that once a line in a discount group (like mix and match)
            //    chooses an offer, the rest of the members of the group will see the offer first.
            //   We keep track of rejected offers to exclude them from consideration. This ensures that once an exclusive offer or best price 
            //    offer is chosen, no other offers one that line are available for use. Example would be if an exclusive multibuy on an item
            //    is activated and a mix and match offer is also available for that item. The exclusive multibuy takes priority and no other
            //    items in that mix and match group should be able to have the mix and match discount.
            HashSet<OfferGroup> appliedOffers = new HashSet<OfferGroup>();
            HashSet<OfferGroup> rejectedOffers = new HashSet<OfferGroup>();
            ApplyPeriodicDiscounts(transaction, ConcurrencyMode.Exclusive, sortedExclusiveOffers, appliedOffers, rejectedOffers);
            ApplyPeriodicDiscounts(transaction, ConcurrencyMode.BestPrice, sortedBestPriceOffers, appliedOffers, rejectedOffers);
            ApplyPeriodicDiscounts(transaction, ConcurrencyMode.Compounded, sortedConcurrentOffers, appliedOffers, rejectedOffers);
        }

        /// <summary>
        /// Given a transaction and some discount processing info, activate the given offers
        ///   to the transaction if applicable.
        /// </summary>
        /// <param name="transaction">Transaction to process.</param>
        /// <param name="concurrencyMode">For this concurrency mode, try to activate the given offers.</param>
        /// <param name="offers">List of offers to attempt to activate.</param>
        /// <param name="appliedOffers">Set of offers which have already been activated.</param>
        /// <param name="rejectedOffers">Set of offers which have already been rejected.</param>
        private static void ApplyPeriodicDiscounts(SalesTransaction transaction, ConcurrencyMode concurrencyMode, IList<OfferGroup> offers, HashSet<OfferGroup> appliedOffers, HashSet<OfferGroup> rejectedOffers)
        {
            // Consider calculable lines only. Ignore voided or return-by-receipt lines.
            foreach (var salesItem in transaction.PriceCalculableSalesLines)
            {
                if (salesItem.PeriodicDiscountPossibilities.Count == 0)
                {
                    continue;
                }

                bool wasDiscountApplied = false;

                // if there are any discounts of the given concurrency mode
                if (salesItem.PeriodicDiscountPossibilities.Any(d => d.ConcurrencyMode == concurrencyMode))
                {
                    // apply the discount and return it if applied
                    DiscountLine registeredDiscount = ApplyValidDiscountFromOffers(salesItem, offers, appliedOffers, rejectedOffers);

                    wasDiscountApplied = registeredDiscount != null;

                    // for exclusive and best price computations, if discount was put on item, mark the rest of possibilities as rejected
                    if (concurrencyMode != ConcurrencyMode.Compounded && registeredDiscount != null)
                    {
                        foreach (var discount in salesItem.PeriodicDiscountPossibilities)
                        {
                            if (discount != registeredDiscount)
                            {
                                rejectedOffers.Add(GetOfferGroup(discount));
                            }
                        }
                    }
                }

                // If processing compound discounts, add all non-rejected, non-compoundable, non-applied ones
                if (concurrencyMode == ConcurrencyMode.Compounded)
                {
                    var compoundableDiscounts = salesItem.PeriodicDiscountPossibilities.Where(d => d.IsCompoundable && d.ConcurrencyMode == ConcurrencyMode.Compounded);
                    var nonThresholdDiscounts = compoundableDiscounts.Where(d => d.PeriodicDiscountType != PeriodicDiscountOfferType.Threshold);

                    // first apply any compounded non-threshold discounts
                    foreach (DiscountLine discount in nonThresholdDiscounts)
                    {
                        OfferGroup offerGroup = GetOfferGroup(discount);
                        if (!rejectedOffers.Contains(offerGroup) && !appliedOffers.Contains(offerGroup) && !salesItem.DiscountLines.Contains(discount))
                        {
                            salesItem.DiscountLines.Add(discount);
                            wasDiscountApplied = true;

                            NetTracer.Information(
                                "DiscountConcurrencyRules.ApplyPeriodicDiscounts(): Applying periodic discount '{0}' to item '{1}' line '{2}'.",
                                discount.OfferId,
                                salesItem.ItemId,
                                salesItem.LineId);
                        }
                    }
                }

                // Set whole quantity of the row as discounted because final discount of this item has now been set
                if (wasDiscountApplied)
                {
                    salesItem.QuantityDiscounted = salesItem.Quantity;
                }
            }

            if (concurrencyMode == ConcurrencyMode.Compounded)
            {
                ApplyCompoundThresholdDiscounts(transaction, appliedOffers, rejectedOffers);
            }
        }

        private static void ApplyCompoundThresholdDiscounts(SalesTransaction transaction, HashSet<OfferGroup> appliedOffers, HashSet<OfferGroup> rejectedOffers)
        {
            // we can only apply a particular threshold offer once, so track which offer group is used when we do.
            var usedThresholdOffers = new Dictionary<string, OfferGroup>(StringComparer.OrdinalIgnoreCase);

            // Consider calculable lines only. Ignore voided or return-by-receipt lines.
            foreach (var salesItem in transaction.PriceCalculableSalesLines)
            {
                if (salesItem.PeriodicDiscountPossibilities.Count == 0)
                {
                    continue;
                }

                bool wasDiscountApplied = false;

                var compoundableDiscounts = salesItem.PeriodicDiscountPossibilities.Where(d => d.IsCompoundable && d.ConcurrencyMode == ConcurrencyMode.Compounded);
                var thresholdDiscounts = compoundableDiscounts.Where(d => d.PeriodicDiscountType == PeriodicDiscountOfferType.Threshold);

                foreach (DiscountLine discount in thresholdDiscounts)
                {
                    OfferGroup offerGroup = GetOfferGroup(discount);
                    if (!rejectedOffers.Contains(offerGroup) && !appliedOffers.Contains(offerGroup) && !salesItem.DiscountLines.Contains(discount))
                    {
                        // don't apply different offer group for already-applied threshold discount
                        if (usedThresholdOffers.ContainsKey(offerGroup.OfferId) && !offerGroup.Equals(usedThresholdOffers[discount.OfferId]))
                        {
                            continue;
                        }

                        var amountForGroup = GetTotalAmountForOfferGroup(transaction, offerGroup);
                        if (amountForGroup >= discount.ThresholdAmountRequired)
                        {
                            salesItem.DiscountLines.Add(discount);
                            wasDiscountApplied = true;

                            usedThresholdOffers.Add(offerGroup.OfferId, offerGroup);

                            NetTracer.Information(
                                "DiscountConcurrencyRules.ApplyPeriodicDiscounts(): Applying periodic discount '{0}' to item '{1}' line '{2}'.",
                                discount.OfferId,
                                salesItem.ItemId,
                                salesItem.LineId);
                        }
                    }
                }

                // Set whole quantity of the row as discounted because final discount of this item has now been set
                if (wasDiscountApplied)
                {
                    salesItem.QuantityDiscounted = salesItem.Quantity;
                }
            }
        }

        private static decimal GetTotalAmountForOfferGroup(SalesTransaction transaction, OfferGroup offerGroup)
        {
            decimal amountForOfferGroup = 0M;

            foreach (var salesLine in transaction.PriceCalculableSalesLines)
            {
                // is line part of this offer group
                var discountLine = salesLine.PeriodicDiscountPossibilities.FirstOrDefault(l => offerGroup.Equals(GetOfferGroup(l)));
                if (discountLine != null)
                {
                    var totalDiscount = 0M;
                    foreach (var appliedDiscount in salesLine.PeriodicDiscountLines())
                    {
                        totalDiscount += GetTotalDiscountAmountForSaleItem(appliedDiscount, salesLine.Price, salesLine.Quantity);
                    }

                    amountForOfferGroup += (salesLine.Price * salesLine.Quantity) - totalDiscount;
                }
            }

            return amountForOfferGroup;
        }

        /// <summary>
        /// Given sales item, and possible offers sorted by priority (biggest discount),
        ///  activate best, valid discount on the item.
        /// </summary>
        /// <param name="salesLine">Item to process.</param>
        /// <param name="offers">Sorted, possible discount offers.</param>
        /// <param name="appliedOffers">Set of offers already applied.</param>
        /// <param name="rejectedOffers">Set of offer already rejected.</param>
        /// <returns>Discount which was activated or null if none were.</returns>
        private static DiscountLine ApplyValidDiscountFromOffers(SalesLine salesLine, IList<OfferGroup> offers, HashSet<OfferGroup> appliedOffers, HashSet<OfferGroup> rejectedOffers)
        {
            DiscountLine selectedPeriodicDiscount = null;
            var offersToPickFrom = offers;

            // If some of this item's discounts have already been applied, they get priority
            bool someOfferAlreadyApplied = salesLine.PeriodicDiscountPossibilities.Any(d => appliedOffers.Contains(GetOfferGroup(d)));
            offersToPickFrom = someOfferAlreadyApplied ? offersToPickFrom.Where(o => appliedOffers.Contains(o)).ToList() : offersToPickFrom;

            // If some of this item's discounts have already been rejected, they shouldn't be an option to choose from
            bool someOfferAlreadyRejected = salesLine.PeriodicDiscountPossibilities.Any(d => rejectedOffers.Contains(GetOfferGroup(d)));
            offersToPickFrom = someOfferAlreadyRejected ? offersToPickFrom.Where(o => !rejectedOffers.Contains(o)).ToList() : offersToPickFrom;

            if (offersToPickFrom.Count > 0)
            {
                // Since offersToPickFrom is sorted by discount amount and filtered for availability, 
                //  we need to find the first offer from the available offers which is also a possible item discount.
                selectedPeriodicDiscount = GetFirstPeriodicDiscountFromOffers(salesLine.PeriodicDiscountPossibilities, offersToPickFrom);
                if (selectedPeriodicDiscount != null && !salesLine.DiscountLines.Contains(selectedPeriodicDiscount))
                {
                    // Apply this discount to the item
                    salesLine.DiscountLines.Add(selectedPeriodicDiscount);

                    // Mark that we've applied this offer
                    appliedOffers.Add(GetOfferGroup(selectedPeriodicDiscount));

                    NetTracer.Information(
                        "DiscountConcurrencyRules.ApplyPeriodicDiscounts(): Applying periodic discount '{0}' to item '{1}' line '{2}'.",
                        selectedPeriodicDiscount.OfferId,
                        salesLine.ItemId,
                        salesLine.LineId);
                }
                else
                {
                    // if not applied, make sure we return null
                    selectedPeriodicDiscount = null;
                }
            }

            return selectedPeriodicDiscount;
        }

        /// <summary>
        /// Returns the first periodic discount, as ordered by the given list of offers.
        /// Or null, if discount is not among the possible offers.
        /// </summary>
        /// <param name="periodicDiscounts">Possible discounts to apply.</param>
        /// <param name="offerList">Sorted list of offers to consider.</param>
        /// <returns>First periodic discount found in offers, or null if none found.</returns>
        private static DiscountLine GetFirstPeriodicDiscountFromOffers(IEnumerable<DiscountLine> periodicDiscounts, IEnumerable<OfferGroup> offerList)
        {
            var joinedDiscounts = (from offer in offerList
                                   join discount in periodicDiscounts
                                     on offer equals GetOfferGroup(discount)
                                   select discount).ToList();

            return joinedDiscounts.FirstOrDefault();
        }

        /// <summary>
        /// Initializes three lists of offers, one for each concurrency type,
        ///   sorted with largest discount offers first.
        /// </summary>
        /// <param name="transaction">Transaction to collect offers from.</param>
        /// <param name="sortedExclusiveOffers">List of exclusive offers.</param>
        /// <param name="sortedBestPriceOffers">List of best price offers.</param>
        /// <param name="sortedConcurrentOffers">List of compound offers.</param>
        private static void GetSortedOfferLists(
            SalesTransaction transaction,
            out IList<OfferGroup> sortedExclusiveOffers,
            out IList<OfferGroup> sortedBestPriceOffers,
            out IList<OfferGroup> sortedConcurrentOffers)
        {
            var discountedAmountForGroup = SavingsPerOfferGroup(transaction);

            InitializeOfferLists(transaction, out sortedExclusiveOffers, out sortedBestPriceOffers, out sortedConcurrentOffers);

            sortedExclusiveOffers = sortedExclusiveOffers.Distinct(new OfferGroup.EqualityComparer()).OrderByDescending(g => discountedAmountForGroup[g]).ToList();
            sortedBestPriceOffers = sortedBestPriceOffers.Distinct(new OfferGroup.EqualityComparer()).OrderByDescending(g => discountedAmountForGroup[g]).ToList();
            sortedConcurrentOffers = sortedConcurrentOffers.Distinct(new OfferGroup.EqualityComparer()).OrderByDescending(g => discountedAmountForGroup[g]).ToList();
        }

        /// <summary>
        /// Creates three lists (one for each concurrency type) which contain all the offers
        ///  which have been applied to the given transaction.
        /// </summary>
        /// <param name="transaction">Transaction to collect offers from.</param>
        /// <param name="sortedExclusiveOffers">List of all exclusive offers.</param>
        /// <param name="sortedBestPriceOffers">List of all best price offers.</param>
        /// <param name="sortedConcurrentOffers">List of all compound offers.</param>
        private static void InitializeOfferLists(
            SalesTransaction transaction,
            out IList<OfferGroup> sortedExclusiveOffers,
            out IList<OfferGroup> sortedBestPriceOffers,
            out IList<OfferGroup> sortedConcurrentOffers)
        {
            sortedExclusiveOffers = new List<OfferGroup>();
            sortedBestPriceOffers = new List<OfferGroup>();
            sortedConcurrentOffers = new List<OfferGroup>();
            List<OfferGroup> sortedAllConcurrentOffers = new List<OfferGroup>();

            var concurrencyForGroup = ConcurrencySettingsPerOfferGroup(transaction);
            foreach (OfferGroup offerGroup in concurrencyForGroup.Keys)
            {
                ConcurrencySettings settings = concurrencyForGroup[offerGroup];
                switch (settings.ConcurrencyMode)
                {
                    case ConcurrencyMode.Exclusive:
                        sortedExclusiveOffers.Add(offerGroup);
                        break;

                    case ConcurrencyMode.BestPrice:
                        sortedBestPriceOffers.Add(offerGroup);
                        break;

                    case ConcurrencyMode.Compounded:
                        sortedAllConcurrentOffers.Add(offerGroup);
                        if (!concurrencyForGroup[offerGroup].IsCompoundable)
                        {
                            sortedConcurrentOffers.Add(offerGroup);
                        }

                        break;
                }
            }

            // If there are best price discounts, compounded discounts count as best price discounts
            if (sortedBestPriceOffers.Count > 0)
            {
                foreach (var offer in sortedAllConcurrentOffers)
                {
                    sortedBestPriceOffers.Add(offer);
                }
            }
        }

        /// <summary>
        /// Find amount saved on the total transaction for each offer group.
        /// </summary>
        /// <param name="transaction">Transaction to collect savings info from.</param>
        /// <returns>Dictionary allowing lookup of savinvg per offer group.</returns>
        private static Dictionary<OfferGroup, decimal> SavingsPerOfferGroup(SalesTransaction transaction)
        {
            Dictionary<OfferGroup, decimal> savingsPerGroup = new Dictionary<OfferGroup, decimal>(new OfferGroup.EqualityComparer());

            foreach (var saleItem in transaction.PriceCalculableSalesLines)
            {
                foreach (var discountItem in saleItem.PeriodicDiscountPossibilities)
                {
                    OfferGroup offerGroup = GetOfferGroup(discountItem);
                    if (!savingsPerGroup.ContainsKey(offerGroup))
                    {
                        savingsPerGroup[offerGroup] = 0;
                    }

                    savingsPerGroup[offerGroup] += GetTotalDiscountAmountForSaleItem(discountItem, saleItem.Price, saleItem.Quantity);
                }
            }

            return savingsPerGroup;
        }

        private static decimal GetTotalDiscountAmountForSaleItem(DiscountLine discountLine, decimal itemPrice, decimal itemQuantity)
        {
            decimal totalDiscount = 0;

            totalDiscount = Math.Max(discountLine.Amount * itemQuantity, (discountLine.Percentage / 100M) * itemPrice * itemQuantity);

            return totalDiscount;
        }

        /// <summary>
        /// Return dictionary that, given offergroup, call tell the concurrency mode of the offer.
        /// </summary>
        /// <param name="transaction">Transaction containing discounts to examine.</param>
        /// <returns>Lookup to go from offer group to concurrency mode for that group.</returns>
        private static Dictionary<OfferGroup, ConcurrencySettings> ConcurrencySettingsPerOfferGroup(SalesTransaction transaction)
        {
            Dictionary<OfferGroup, ConcurrencySettings> concurrencySettingsPerGroup = new Dictionary<OfferGroup, ConcurrencySettings>(new OfferGroup.EqualityComparer());

            foreach (var saleItem in transaction.PriceCalculableSalesLines)
            {
                foreach (var discountItem in saleItem.PeriodicDiscountPossibilities)
                {
                    OfferGroup offerGroup = GetOfferGroup(discountItem);
                    if (!concurrencySettingsPerGroup.ContainsKey(offerGroup))
                    {
                        var groupSettings = new ConcurrencySettings
                        {
                            ConcurrencyMode = discountItem.ConcurrencyMode,
                            IsCompoundable = discountItem.IsCompoundable
                        };

                        concurrencySettingsPerGroup.Add(offerGroup, groupSettings);
                    }
                }
            }

            return concurrencySettingsPerGroup;
        }

        /// <summary>
        /// This struct represents a unique discount offer application on the transaction.
        /// </summary>
        [DebuggerDisplay("OfferId = {OfferId}; DiscountGroup = {DiscountGroup}")]
        private struct OfferGroup
        {
            /// <summary>
            /// Offer Id for the Offer.
            /// </summary>
            public string OfferId;

            /// <summary>
            /// String identifying unique set of sales lines which much be discounted together.
            ///   This is used by MixAndMatch to identify a particular application of the offer to a group of items.
            /// </summary>
            public string DiscountGroup;

            /// <summary>
            /// Eqality comparer for offer group objects.
            /// </summary>
            public class EqualityComparer : IEqualityComparer<OfferGroup>
            {
                /// <summary>
                /// Indicates whether the current object is equal to another object of the same type.
                /// </summary>
                /// <param name="x">An object to compare.</param>
                /// <param name="y">Another object to compare.</param>
                /// <returns><c>true</c> if the current object is equal to the other parameter; otherwise, <c>false</c>.</returns>
                public bool Equals(OfferGroup x, OfferGroup y)
                {
                    return string.Equals(x.DiscountGroup, y.DiscountGroup, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(x.OfferId, y.OfferId, StringComparison.OrdinalIgnoreCase);
                }

                /// <summary>
                /// Get hash code.
                /// </summary>
                /// <param name="offerGroup">Offer group.</param>
                /// <returns>The hash code.</returns>
                public int GetHashCode(OfferGroup offerGroup)
                {
                    return offerGroup.OfferId.GetHashCode() ^ offerGroup.DiscountGroup.GetHashCode();
                }
            }
        }

        /// <summary>
        /// Collects concurrency-related settings for an offer.
        /// </summary>
        [DebuggerDisplay("Concurrency = {ConcurrencyMode}; Compoundable = {IsCompoundable}")]
        private struct ConcurrencySettings
        {
            /// <summary>
            /// What type of concurrency is set on the offer.
            /// </summary>
            public ConcurrencyMode ConcurrencyMode;

            /// <summary>
            /// Can the offer type be compounded (e.g. Unit price/offer price can't be stacked, but discount percent can be).
            /// </summary>
            public bool IsCompoundable;
        }
    }
}
