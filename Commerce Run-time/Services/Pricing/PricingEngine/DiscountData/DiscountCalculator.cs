/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Services.PricingEngine.DiscountData
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Text;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Retail.Diagnostics;

    /// <summary>
    /// This class contains methods used to perform the discount calculations on a transaction, 
    /// determining the correct discounts to apply to the transaction.
    /// </summary>
    public class DiscountCalculator
    {
#if DEBUG
        internal const string AppliedMarginalValueAlgorithmKey = "DiscountCalculator.AppliedMarginalValueAlgorithm";
        internal const string StepCountKey = "DiscountCalculator.StepCount";
        internal const string HasTooManyDiscountApplicationsKey = "DiscountCalculator.HasTooManyDiscountApplications";
        internal const string HasOverlappingDiscountKey = "DiscountCalculator.HasOverlappingDiscountKey";
        internal const string AllOptimizedForBestDealKey = "DiscountCalculator.AllOptimizedForBestDeal";
        internal const string RemovedUnqualifiedDiscountsKey = "DiscountCalculator.RemovedUnqualifiedDiscounts";
        internal const string IsOptimizedMixMatchOneLineGroupKey = "DiscountCalculator.IsOptimizedMixMatchOneLineGroup";
        internal const string IsPartiallyOptimizedMixMatchOneLineGroupKey = "DiscountCalculator.IsPartiallyOptimizedMixMatchOneLineGroup";
        internal const string QuantitiesAfterPartiallyOptimizedMixMatchOneLineGroupKey = "DiscountCalculator.QuantitiesAfterPartiallyOptimizedMixMatchOneLineGroup";
        internal const string RelativePriceDictionaryKey = "DiscountCalculator.RelativePriceDictionary";
#endif

        internal static readonly bool EnableFastMode = true;

        private const int InvalidIndex = -1;
        private const string KeyDelimiter = "|";

#if DEBUG
        [ThreadStatic]
        private static bool logDiscountDetails;

        private long stepCount = 0;
        private long pathCount = 0;
#endif

        private Dictionary<long, List<DiscountBase>> itemDiscountsLookup = new Dictionary<long, List<DiscountBase>>();
        private Dictionary<string, DiscountBase> offerIdToDiscountsLookup = new Dictionary<string, DiscountBase>(StringComparer.OrdinalIgnoreCase);
        private PriceContext priceContext;
        private string currencyCode;
        private IEnumerable<long> allPriceGroups;
        private IPricingDataManagerV2 pricingDataManager;
        private bool enableCache = false;

        /// <summary>
        /// Initializes a new instance of the DiscountCalculator class for the specified transaction.
        /// </summary>
        /// <param name="transaction">The transaction to calculate the discounts for.</param>
        /// <param name="currencyCode">The currency code.</param>
        /// <param name="priceContext">The pricing context.</param>
        /// <param name="pricingDataManager">The pricing data manager.</param>
        public DiscountCalculator(SalesTransaction transaction, string currencyCode, PriceContext priceContext, IPricingDataManagerV2 pricingDataManager)
        {
            this.currencyCode = currencyCode;
            this.priceContext = priceContext;
            this.allPriceGroups = PriceContextHelper.GetAllPriceGroupIdsForDiscount(priceContext);
            this.pricingDataManager = pricingDataManager;
            this.InitializeDiscounts(transaction);

#if DEBUG
            Debug.WriteLine("Max step count [{0}]", priceContext.MaxBestDealAlgorithmStepCount);
#endif
        }

#if DEBUG
        private enum DebugLogHeader : int
        {
            Step = 0,
            Path = 1,
        }
#endif

#if DEBUG
        internal static bool LogDiscountDetails
        {
            get { return logDiscountDetails; }
            set { logDiscountDetails = value; }
        }
#endif

        /// <summary>
        /// Determine the best set of discounts to apply to the specified transaction, and apply those discounts.
        /// </summary>
        /// <param name="transaction">The transaction to perform discounting on.</param>
        public void CalculateDiscounts(SalesTransaction transaction)
        {
            if (transaction == null)
            {
                throw new ArgumentException("A value for transaction must be specified", "transaction");
            }

            DiscountableItemGroup[] discountableItemGroups = DiscountCalculator.GetDiscountableItems(transaction, this.priceContext);

            DiscountableItemGroup[] positiveDiscountableItemGroups = discountableItemGroups.Where(p => p.Quantity > 0).ToArray();
            DiscountableItemGroup[] negativeDiscountableItemGroups = discountableItemGroups.Where(p => p.Quantity < 0).ToArray();

            if (positiveDiscountableItemGroups.Length > 0)
            {
                this.CalculateAndApplyBestDiscounts(transaction, positiveDiscountableItemGroups, false);
            }

            if (negativeDiscountableItemGroups.Length > 0)
            {
                foreach (DiscountableItemGroup group in negativeDiscountableItemGroups)
                {
                    group.NegateQuantity();
                }

                this.CalculateAndApplyBestDiscounts(transaction, negativeDiscountableItemGroups, true);
            }
        }

        /// <summary>
        /// Gets the groups of discountable items present on the transaction, grouped by product and variant identifier.
        /// </summary>
        /// <param name="transaction">The current transaction.</param>
        /// <param name="priceContext">Price context.</param>
        /// <returns>The discountable item groups.</returns>
        /// <remarks>It's really private, internal for test.</remarks>
        internal static DiscountableItemGroup[] GetDiscountableItems(SalesTransaction transaction, PriceContext priceContext)
        {
            Dictionary<string, DiscountableItemGroup> items = new Dictionary<string, DiscountableItemGroup>(StringComparer.OrdinalIgnoreCase);
            var itemIds = PriceContextHelper.GetItemIds(transaction);

            if (itemIds.Count != priceContext.ItemCache.Count)
            {
                var missingItemIds = itemIds.Where(id => !priceContext.ItemCache.ContainsKey(id));
                ThrowErrorForInvalidItems(missingItemIds);
            }

            foreach (SalesLine line in transaction.PriceCalculableSalesLines)
            {
                if (!line.IsPriceOverridden && !line.IsManuallyDiscounted)
                {
                    string key = string.Concat(line.Price, KeyDelimiter, line.ItemId, KeyDelimiter, line.ProductId, KeyDelimiter, line.SalesOrderUnitOfMeasure, KeyDelimiter, line.Quantity > 0 ? 1 : -1);
                    if (items.ContainsKey(key))
                    {
                        items[key].Add(line);
                    }
                    else
                    {
                        items.Add(key, new DiscountableItemGroup(line, priceContext) { ExtendedProperties = PriceContextHelper.GetItem(priceContext, line.ItemId) });
                    }
                }
            }

            return items.Values.ToArray();
        }

        /// <summary>
        /// Build 3 sets of items with overlapping discounts.
        /// </summary>
        /// <param name="itemsWithOverlappingDiscounts">Hast set of overlapped item group indices.</param>
        /// <param name="itemsWithOverlappingDiscountsCompoundedOnly">Hast set of overlapped item group indices, compounded only.</param>
        /// <param name="itemGroupIndexToDiscountsLookup">Item group index to discounts lookup.</param>
        /// <param name="discounts">Discount collection.</param>
        /// <remarks>
        /// Prerequisite: SetupOptimization.
        /// </remarks>
        internal static void BuildItemsWithOverlappingDiscounts(
            HashSet<int> itemsWithOverlappingDiscounts,
            HashSet<int> itemsWithOverlappingDiscountsCompoundedOnly,
            Dictionary<int, List<DiscountBase>> itemGroupIndexToDiscountsLookup,
            IEnumerable<DiscountBase> discounts)
        {
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalculator.BuildItemsWithOverlappingDiscounts", 1))
            {
                itemsWithOverlappingDiscounts.Clear();
                itemsWithOverlappingDiscountsCompoundedOnly.Clear();
                itemGroupIndexToDiscountsLookup.Clear();

                // Build itemGroupIndexToDiscountsLookup.
                foreach (DiscountBase discount in discounts)
                {
                    if (!discount.IsFinished)
                    {
                        foreach (KeyValuePair<int, HashSet<decimal>> itemPair in discount.ItemGroupIndexToDiscountLineNumberSetMap)
                        {
                            int itemGroupIndex = itemPair.Key;
                            List<DiscountBase> discountsForItemGroupIndex = null;
                            if (itemGroupIndexToDiscountsLookup.TryGetValue(itemGroupIndex, out discountsForItemGroupIndex))
                            {
                                discountsForItemGroupIndex.Add(discount);
                            }
                            else
                            {
                                itemGroupIndexToDiscountsLookup.Add(itemGroupIndex, new List<DiscountBase>() { discount });
                            }
                        }
                    }
                }

                // Build itemsWithOverlappingDiscounts and itemsWithOverlappingDiscountsCompoundedOnly.
                foreach (KeyValuePair<int, List<DiscountBase>> pair in itemGroupIndexToDiscountsLookup)
                {
                    int itemGroupIndex = pair.Key;
                    List<DiscountBase> discountsForItemGroupIndex = pair.Value;

                    if (discountsForItemGroupIndex.Count > 1)
                    {
                        itemsWithOverlappingDiscounts.Add(itemGroupIndex);

                        bool isCompoundedOnly = true;
                        foreach (DiscountBase discount in discountsForItemGroupIndex)
                        {
                            if (discount.ConcurrencyMode != ConcurrencyMode.Compounded)
                            {
                                isCompoundedOnly = false;
                                break;
                            }
                        }

                        if (isCompoundedOnly)
                        {
                            itemsWithOverlappingDiscountsCompoundedOnly.Add(itemGroupIndex);
                        }
                    }
                }
            }
        }

        [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Performance", "CA1809:AvoidExcessiveLocals", Justification = "Grandfathered.")]
        internal static bool ReduceOverlappedOfferAndQuantityDiscountsPerItem(
            DiscountableItemGroup[] discountableItemGroups,
            decimal[] remainingQuantities,
            Dictionary<int, List<DiscountBase>> itemGroupIndexToDiscountsLookup,
            HashSet<int> itemsWithOverlappingDiscounts)
        {
            // Reducing overlapped discounts (per item) simplifies best-deal algorithm dramatically. 
            // In many cases, we can figure out best-deal (per item) without going through best-deal algorithm.
            //
            // Per method name, it works on discount offer and quantity discount per item if possible.
            // For discount offer, it can always be a candidate to compare for any item.
            // For quantity discount, it may or may not be a candidate to compare. See MultibuyDiscount.GetSingleItemNonOverlappedDiscountResult
            // 
            // Cases (See examples in DiscountCalculatorUnitTests)
            // 1. Multiple discount offers and quantity discounts, with at most one Compounded, and no addition compounded discounts on the item.
            //    + Just pick the best one. If a quantity discount can be a candidate for the item, we'd leave it alone.
            // 2. Multiple compounded discount offers and quantity discounts as candidates, along with non-compounded (best price) ones.
            //    + Non-compounded discounts offer and quantity discounts can compare and reduce as usual.
            //    + Compound multiple compounded candidate into one (the compounded candidate), and compare and reduce it against non-compounded (best price) ones.
            // 3. Has compounded discounts that may take partial quantity from the item, e.g. mix and match, and some quantity discount.
            // 3.1. Discount offers and quantity discounts are non-Compounded, this is actually case 1.
            // 3.2. All discount offers and quantity discounts to compare but one is compounded.
            //      + If compounded is worse, you can't reduce it.
            //      + Compounded if better can reduce non-compouned (best price) discounts for the item.
            //      + Non-compounded discounts offer and quantity discounts can compare and reduce as usual.
            // 3.2. Multiple discount offers and quantity discounts as candidates, along with non-compounded (best price) ones.
            //      + If compounded candidate (See case 2) is worse, you can't reduce it.
            //      + Compounded candidate if better can reduce non-compouned (best price) discounts for the item.
            //      + Non-compounded discounts offer and quantity discounts can compare and reduce as usual.
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalculator.ReduceOverlappedOfferAndQuantityDiscounts", 1))
            {
                bool isReduced = false;
                foreach (int itemGroupIndex in itemsWithOverlappingDiscounts)
                {
                    List<DiscountBase> discounts = null;
                    if (itemGroupIndexToDiscountsLookup.TryGetValue(itemGroupIndex, out discounts))
                    {
                        int numberOfNonCompoundedDiscountsExcludingDiscountsLikelyEvaluatedWithOtherItems = 0;

                        // Mix and match may take away partial quantity, like 1 out of 3, which makes comparison of quantity discount tricky.
                        // Same can be true for some quantity discounts where a discount line covers mutliple items.
                        bool hasDiscountsThatMayTakePartialQuantity = false;
                        bool hasCompoundedDiscountsLikelyEvaluatedWithOtherItems = false;

                        // We will later make a compounded candidate from the following variable and compare it against other non-compounded (best price) candidates.
                        List<DiscountBase> discountsCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItems = new List<DiscountBase>();

                        foreach (DiscountBase discount in discounts)
                        {
                            bool isLikelyEvaluatedWithOtherItems = discount.IsItemLikelyEvaluatedWithOtherItems(itemGroupIndex);
                            if (discount.CanCompound)
                            {
                                if (isLikelyEvaluatedWithOtherItems)
                                {
                                    hasCompoundedDiscountsLikelyEvaluatedWithOtherItems = true;
                                }
                                else
                                {
                                    // Standalone simple discount for the item.
                                    discountsCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItems.Add(discount);
                                }
                            }
                            else
                            {
                                // Exclusive or best price
                                if (!isLikelyEvaluatedWithOtherItems)
                                {
                                    numberOfNonCompoundedDiscountsExcludingDiscountsLikelyEvaluatedWithOtherItems++;
                                }
                            }

                            if (isLikelyEvaluatedWithOtherItems)
                            {
                                hasDiscountsThatMayTakePartialQuantity = true;
                            }
                        }

                        decimal price = discountableItemGroups[itemGroupIndex].Price;
                        decimal quantity = remainingQuantities[itemGroupIndex];

                        int numberOfCompoundedDiscountsExcludingDiscountsLikelyEvaluatedWithOtherItems = discountsCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItems.Count;

                        // This tells whether to compounded multiple compounded discounts into one, and compare the compounded one with other best price discounts.
                        bool countAllCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItemsAsOne = false;
                        List<SingleItemNonOverlappedDiscountResult> compoundedResultsExcludingDiscountsLikelyEvaluatedWithOtherItemsSorted = new List<SingleItemNonOverlappedDiscountResult>();
                        decimal unitDiscountAmountCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItems = decimal.Zero;
                        bool isCompoundedDiscountAsOneContingentOnOtherDiscounts = true;

                        if (numberOfCompoundedDiscountsExcludingDiscountsLikelyEvaluatedWithOtherItems >= 2)
                        {
                            countAllCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItemsAsOne = true;
                            foreach (DiscountBase discount in discountsCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItems)
                            {
                                SingleItemNonOverlappedDiscountResult result = discount.GetSingleItemNonOverlappedDiscountResult(itemGroupIndex, price, quantity);
                                if (result.IsApplicable)
                                {
                                    compoundedResultsExcludingDiscountsLikelyEvaluatedWithOtherItemsSorted.Add(result);
                                }
                                else
                                {
                                    countAllCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItemsAsOne = false;
                                    break;
                                }
                            }

                            if (countAllCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItemsAsOne)
                            {
                                compoundedResultsExcludingDiscountsLikelyEvaluatedWithOtherItemsSorted.Sort(SingleItemNonOverlappedDiscountResult.GetComparison());

                                bool hasDiscountContigentOnOtherDiscounts = false;
                                for (int i = 0; i < compoundedResultsExcludingDiscountsLikelyEvaluatedWithOtherItemsSorted.Count; i++)
                                {
                                    SingleItemNonOverlappedDiscountResult result = compoundedResultsExcludingDiscountsLikelyEvaluatedWithOtherItemsSorted[i];
                                    RetailDiscountLine discountLineDefinition = new RetailDiscountLine();
                                    discountLineDefinition.DiscountMethod = (int)result.DiscountMethod;
                                    discountLineDefinition.OfferPrice = result.OfferPrice;
                                    discountLineDefinition.DiscountAmount = result.DiscountAmount;
                                    discountLineDefinition.DiscountPercent = result.DiscountPercentage;
                                    unitDiscountAmountCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItems += OfferDiscount.GetUnitDiscountAmount(discountLineDefinition, price - unitDiscountAmountCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItems);

                                    if (!result.IsIndependentOfOverlappedDiscounts)
                                    {
                                        hasDiscountContigentOnOtherDiscounts = true;
                                    }
                                }

                                if (!hasDiscountContigentOnOtherDiscounts)
                                {
                                    isCompoundedDiscountAsOneContingentOnOtherDiscounts = false;
                                }
                            }
                        }

                        bool compareAgainstCompoundedDiscounts = countAllCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItemsAsOne;
                        bool removeCompoundedDiscounts = false;

                        int totalNumberOfDiscountsExcludingMixAndMatch = numberOfCompoundedDiscountsExcludingDiscountsLikelyEvaluatedWithOtherItems + numberOfNonCompoundedDiscountsExcludingDiscountsLikelyEvaluatedWithOtherItems;

                        // We have at least one non-compounded discount.
                        if (totalNumberOfDiscountsExcludingMixAndMatch >= 2 && numberOfNonCompoundedDiscountsExcludingDiscountsLikelyEvaluatedWithOtherItems >= 1)
                        {
                            DiscountBase[] discountsToCompare = null;
                            if (compareAgainstCompoundedDiscounts)
                            {
                                discountsToCompare = discounts.Where(p => !p.CanCompound && p.PeriodicDiscountType != PeriodicDiscountOfferType.MixAndMatch).ToArray();
                            }
                            else
                            {
                                discountsToCompare = discounts.Where(p => p.PeriodicDiscountType != PeriodicDiscountOfferType.MixAndMatch).ToArray();
                            }

                            HashSet<int> discountIndexToRemoveSet = new HashSet<int>();
                            for (int left = 0; left < discountsToCompare.Length; left++)
                            {
                                if (discountIndexToRemoveSet.Contains(left))
                                {
                                    continue;
                                }

                                SingleItemNonOverlappedDiscountResult leftResult = discountsToCompare[left].GetSingleItemNonOverlappedDiscountResult(itemGroupIndex, price, quantity);

                                // (Left) non-compounded (best price) discount to compare against compounded discounts.
                                if (compareAgainstCompoundedDiscounts)
                                {
                                    if (leftResult.UnitDiscountAmount < unitDiscountAmountCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItems)
                                    {
                                        // Compounded discounts are better, remove left 
                                        // if no mix and match or other discount can take partial quantity away, or
                                        //    any discount for the item in the compounded candidate is independent.
                                        if (!(hasDiscountsThatMayTakePartialQuantity && isCompoundedDiscountAsOneContingentOnOtherDiscounts))
                                        {
                                            discountIndexToRemoveSet.Add(left);
                                            continue;
                                        }
                                    }
                                    else
                                    {
                                        // Compounded discounts are worse, remove them 
                                        // if no additional compounded discount, and 
                                        //   (no mix and match or other discount can take partial quantity away or
                                        //    left result is independent)
                                        if (!hasCompoundedDiscountsLikelyEvaluatedWithOtherItems &&
                                            (leftResult.IsIndependentOfOverlappedDiscounts || !hasDiscountsThatMayTakePartialQuantity))
                                        {
                                            removeCompoundedDiscounts = true;
                                            compareAgainstCompoundedDiscounts = false;
                                        }
                                    }
                                }

                                // 1 on 1 discount comparison.
                                for (int right = left + 1; right < discountsToCompare.Length; right++)
                                {
                                    if (discountIndexToRemoveSet.Contains(right))
                                    {
                                        // right continue;
                                        continue;
                                    }

                                    SingleItemNonOverlappedDiscountResult rightResult = discountsToCompare[right].GetSingleItemNonOverlappedDiscountResult(itemGroupIndex, price, quantity);

                                    if (leftResult.IsApplicable && rightResult.IsApplicable)
                                    {
                                        bool isRemoved = false;
                                        if (leftResult.UnitDiscountAmount >= rightResult.UnitDiscountAmount)
                                        {
                                            // Don't remove compounded if we have also mix and match compounded
                                            if (!(hasCompoundedDiscountsLikelyEvaluatedWithOtherItems && rightResult.CanCompound) &&
                                                (leftResult.IsIndependentOfOverlappedDiscounts || !hasDiscountsThatMayTakePartialQuantity))
                                            {
                                                discountIndexToRemoveSet.Add(right);
                                                isRemoved = true;
                                            }
                                        }

                                        if (!isRemoved && leftResult.UnitDiscountAmount <= rightResult.UnitDiscountAmount)
                                        {
                                            // Don't remove compounded if we have also mix and match compounded
                                            if (!(hasCompoundedDiscountsLikelyEvaluatedWithOtherItems && leftResult.CanCompound) &&
                                                (rightResult.IsIndependentOfOverlappedDiscounts || !hasDiscountsThatMayTakePartialQuantity))
                                            {
                                                discountIndexToRemoveSet.Add(left);
                                            }
                                        }
                                    }
                                }
                            }

                            foreach (int discountIndexToRemove in discountIndexToRemoveSet)
                            {
                                DiscountBase discountWithItemToRemove = discountsToCompare[discountIndexToRemove];
                                discountWithItemToRemove.RemoveItemIndexGroupFromLookups(itemGroupIndex);
                                discountWithItemToRemove.CleanupLookups();
                                isReduced = true;
                            }

                            if (removeCompoundedDiscounts)
                            {
                                foreach (DiscountBase discountWithItemToRemove in discountsCompoundedExcludingDiscountsLikelyEvaluatedWithOtherItems)
                                {
                                    discountWithItemToRemove.RemoveItemIndexGroupFromLookups(itemGroupIndex);
                                    discountWithItemToRemove.CleanupLookups();
                                    isReduced = true;
                                }
                            }
                        }
                    }
                }

                return isReduced;
            }
        }

        internal static bool RemoveFinishedDiscounts(List<DiscountBase> discounts)
        {
            int originalCount = discounts.Count;
            discounts.RemoveAll(p => p.IsFinished);

            return originalCount > discounts.Count;
        }

#if DEBUG
        internal static void SetDebugDataOnTransaction(SalesTransaction transaction, string key, object value)
        {
            transaction.GetParameterSet()[GetInternalDebugKey(key)] = value;
        }

        internal static object GetDebugDataOnTransaction(SalesTransaction transaction, string key)
        {
            return transaction.GetParameterSet()[GetInternalDebugKey(key)];
        }

        internal static string GetQuantityCountKeyForNonOverlappedBestDeal(string offerId)
        {
            return "NonOverlappedBestDealQuantityCount:" + offerId;
        }

        internal static string GetQuantityCountKeyForNonOverlappedOptimized(string offerId)
        {
            return "NonOverlappedOptimizedQuantityCount:" + offerId;
        }

        internal static string GetStepCountKeyForDiscount(string offerId)
        {
            return "StepCountKey:" + offerId;
        }

        internal static string GetStepCountKeyForExclusive(int priority)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "StepCountKey:EX:{0}", priority);
        }

        internal static string GetStepCountKeyForNonExclusive(int priority)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "StepCountKey:BPCP:{0}", priority);
        }

        internal static string GetAppliedMarginalValueAlgorithmKeyForDiscount(string offerId)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}:OFFER:{1}", AppliedMarginalValueAlgorithmKey, offerId);
        }

        internal static string GetAppliedMarginalValueAlgorithmKeyForPriority(int priority)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}:P:{1}", AppliedMarginalValueAlgorithmKey, priority);
        }

        internal static void DebugSetQuantityAppliedOnSalesTransaction(
            string naturalKey,
            SalesTransaction transaction,
            List<AppliedDiscountApplication> bestDiscountPath,
            DiscountBase discount)
        {
            decimal quantityApplied = decimal.Zero;
            foreach (AppliedDiscountApplication appliedDiscountApplication in bestDiscountPath)
            {
                if (appliedDiscountApplication.DiscountApplication.Discount == discount)
                {
                    foreach (KeyValuePair<int, decimal> pair in appliedDiscountApplication.ItemQuantities)
                    {
                        quantityApplied += pair.Value;
                    }
                }
            }

            SetDebugDataOnTransaction(transaction, naturalKey, quantityApplied);
        }

        internal static void DebugSetRemainingQuantitiesOnSalesTransaction(
            string naturalKey,
            SalesTransaction transaction,
            decimal[] remainingQuantities)
        {
            SetDebugDataOnTransaction(transaction, naturalKey, remainingQuantities);
        }

        private static string GetInternalDebugKey(string naturalKey)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "!DBG@{0}#DBG$", naturalKey);
        }

        private static void WriteDebugInfoForDiscountApplications(string header, DiscountApplication[] exclusiveOrBestDiscountApplications, DiscountableItemGroup[] discountableItemGroups)
        {
            if (logDiscountDetails)
            {
                Debug.WriteLine("[{0}] possible discount applications: {1}", header, exclusiveOrBestDiscountApplications.Count());

                foreach (DiscountApplication discountApplication in exclusiveOrBestDiscountApplications)
                {
                    Debug.WriteLine("  [{0}] deal [{1:0.##}] $ off [{2:0.##}] % off [{3:0.##}] sort [{4}] v [{5:0.##}]  ", discountApplication.Discount.OfferId, discountApplication.DealPriceValue, discountApplication.DiscountAmountValue, discountApplication.DiscountPercentValue, discountApplication.SortIndex, discountApplication.SortValue);

                    foreach (KeyValuePair<int, decimal> pair in discountApplication.ItemQuantities)
                    {
                        int itemGroupIndex = pair.Key;
                        decimal quantity = pair.Value;
                        Debug.WriteLine("    [{0}] for [{1}]-[{2}] q [{3}]", itemGroupIndex, discountableItemGroups[itemGroupIndex].ItemId, discountableItemGroups[itemGroupIndex].ProductId, quantity);
                    }
                }
            }
        }
#endif

        private static void SetAppliedDiscountStackFromBestDiscountPath(
            List<AppliedDiscountApplication> bestDiscountPath,
            Stack<AppliedDiscountApplication> appliedDiscountsStack)
        {
            appliedDiscountsStack.Clear();
            foreach (AppliedDiscountApplication appliedDiscountApplication in bestDiscountPath)
            {
                appliedDiscountsStack.Push(appliedDiscountApplication);
            }
        }

        /// <summary>
        /// Gets the remaining possible applications after using a compounding discount.
        /// </summary>
        /// <param name="appliedDiscountsStack">The currently applied discounts in this path.</param>
        /// <param name="possibleDiscountApplications">The possible discount applications.</param>
        /// <param name="nextIndex">The next index in the possible applications to consider.</param>
        /// <param name="remainingQuantitiesForCoumpound">The remaining quantities for compound.</param>
        /// <param name="remainingApplications">The remaining applications that are possible.</param>
        private static void GetRemainingApplicationsForCompoundedDiscount(
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            DiscountApplication[] possibleDiscountApplications,
            int nextIndex,
            decimal[] remainingQuantitiesForCoumpound,
            ref BitSet remainingApplications)
        {
            // For compounding discounts, it's a bit more complicated, since this particular discount can only apply to each unit once, 
            // and each unit should also remove any non-compounding discounts from the possibilities.
            // Due to the order that we do processing in, this particular discount must be at the top of the stack, so once we encounter a different application, we can stop.
            // We also should allow the current discount to be processed again as long as the remaining quantities are still sufficient to trigger it.  
            // If they are not, the current discount cannot be applied again, so it should be removed from the remaining applications.
            // Also, since compounding discounts will be at the end of the remaining applications, we know that no discounts other than the current one can 
            // be eliminated by applying this discount (since a compounding discount cannot exclude any other compounding discount from applying.
            // The match needs to be on offer ID to prevent a compound discount that has multiple tiers (quantity, etc.) from applying more than once.
            AppliedDiscountApplication[] currentApplications = appliedDiscountsStack.ToArray();

            for (int remainingIndex = nextIndex; remainingIndex < possibleDiscountApplications.Length; remainingIndex++)
            {
                decimal[] remainingQuantitiesAfterDiscount = (decimal[])remainingQuantitiesForCoumpound.Clone();

                for (int x = 0; x < currentApplications.Length; x++)
                {
                    if (remainingApplications[remainingIndex] && !currentApplications[x].DiscountApplication.CanCompound(possibleDiscountApplications[remainingIndex]))
                    {
                        for (int y = 0; y < remainingQuantitiesAfterDiscount.Length; y++)
                        {
                            decimal quantity = decimal.Zero;
                            if (currentApplications[x].ItemQuantities.TryGetValue(y, out quantity))
                            {
                                remainingQuantitiesAfterDiscount[y] -= quantity;
                            }

                            decimal quantityNeeded = decimal.Zero;
                            if (possibleDiscountApplications[remainingIndex].ItemQuantities.TryGetValue(y, out quantityNeeded) &&
                                remainingQuantitiesAfterDiscount[y] < quantityNeeded)
                            {
                                remainingApplications[remainingIndex] = false;
                            }
                        }
                    }
                }
            }
        }

        private static void FixRemainingQuantitiesAfterApplyingDiscountApplication(
            AppliedDiscountApplication appliedDiscountApplication,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCoumpound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup)
        {
            // This works for optimized discount applications. When you get an applied discount application, you really apply it.
            // For true best-value algorithm, which tries all possible combination of discount applications, it doesn't use this.
            // The best-value algorithm is the last one in each round of exclusive non-threshold, best price or compounded non-threshold,
            // exclusive threshold, best price or compounded threshold. After each round,
            // we refresh itemGroupIndexToCompoundedOfferToQuantityLookup in SetAppliedDiscountApplicationStackAndReduceRemainingQuantities.
            foreach (KeyValuePair<int, decimal> pair in appliedDiscountApplication.ItemQuantities)
            {
                int itemGroupIndex = pair.Key;
                decimal quantity = pair.Value;

                if (appliedDiscountApplication.DiscountApplication.Discount.CanCompound)
                {
                    FillItemGroupIndexToCompoundedQuantityLookup(
                        itemGroupIndexToCompoundedOfferToQuantityLookup,
                        appliedDiscountApplication.DiscountApplication.Discount,
                        itemGroupIndex,
                        quantity);

                    Dictionary<string, decimal> compoundedOfferToQuantityLookup = null;
                    decimal highestQuantityForOneCompoundedOffer = decimal.Zero;                    
                    if (itemGroupIndexToCompoundedOfferToQuantityLookup.TryGetValue(itemGroupIndex, out compoundedOfferToQuantityLookup))
                    {
                        highestQuantityForOneCompoundedOffer = compoundedOfferToQuantityLookup.Max(p => p.Value);
                    }

                    remainingQuantities[itemGroupIndex] = Math.Max(decimal.Zero, remainingQuantitiesForCoumpound[itemGroupIndex] - highestQuantityForOneCompoundedOffer);
                }
                else
                {
                    remainingQuantities[itemGroupIndex] -= quantity;
                    remainingQuantitiesForCoumpound[itemGroupIndex] -= quantity;
                }
            }
        }

        /// <summary>
        /// Gets the remaining possible applications after using a non-compounding discount.
        /// </summary>
        /// <param name="possibleDiscountApplications">The possible discount applications.</param>
        /// <param name="newAppliedDiscountApplication">The newly applied discount application.</param>
        /// <param name="nextIndex">The next index in the possible applications to consider.</param>
        /// <param name="remainingQuantities">The remaining quantities of items.</param>
        /// <param name="remainingQuantitiesForCoumpound">The remaining quantities for compound.</param>
        /// <param name="remainingApplications">The remaining applications that are possible.</param>
        /// <param name="availableItemDiscounts">The discounts that are available for each discountable item group.</param>
        private static void GetRemainingApplicationsForNonCompoundedDiscount(
            DiscountApplication[] possibleDiscountApplications,
            AppliedDiscountApplication newAppliedDiscountApplication,
            int nextIndex,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCoumpound,
            ref BitSet remainingApplications,
            BitSet[] availableItemDiscounts)
        {
            foreach (KeyValuePair<int, decimal> pair in newAppliedDiscountApplication.ItemQuantities)
            {
                int itemGroupIndex = pair.Key;
                decimal quantity = pair.Value;
                remainingQuantities[itemGroupIndex] -= quantity;
                remainingQuantitiesForCoumpound[itemGroupIndex] -= quantity;

                // As a slight performance benefit, if this remaining quantity went to zero, remove any remaining discount applications that needed this item
                if (remainingQuantities[itemGroupIndex] == 0M && possibleDiscountApplications[nextIndex].ItemQuantities.ContainsKey(itemGroupIndex))
                {
                    remainingApplications = remainingApplications.And(availableItemDiscounts[itemGroupIndex].Not());
                }
            }

            // Now remove any remaining discount applications that can no longer be applied
            for (int x = 0; x < remainingApplications.Length; x++)
            {
                if (remainingApplications[x])
                {
                    foreach (KeyValuePair<int, decimal> pair in possibleDiscountApplications[x].ItemQuantities)
                    {
                        int itemGroupIndex = pair.Key;
                        decimal quantity = pair.Value;

                        if (remainingQuantities[itemGroupIndex] < quantity)
                        {
                            // This discount can't be applied
                            remainingApplications[x] = false;
                        }
                    }
                }
            }
        }

        private static void PrepareAvailableItemDiscountBitSes(BitSet[] availableItemDiscounts, DiscountApplication[] discountApplications)
        {
            // Populate the listing of discounts applications that require each specific item
            for (int itemGroupIndex = 0; itemGroupIndex < availableItemDiscounts.Length; itemGroupIndex++)
            {
                availableItemDiscounts[itemGroupIndex] = new BitSet(discountApplications.Select(p => p.ItemQuantities.ContainsKey(itemGroupIndex)).ToArray());
            }
        }

        /// <summary>
        /// Throws error and logs the invalid item Ids on the transaction.
        /// </summary>
        /// <param name="invalidItemIds">Item Ids for items not in the database.</param>
        /// <exception cref="DataValidationException">Thrown if the invalid item Ids are non-empty.</exception>
        private static void ThrowErrorForInvalidItems(IEnumerable<string> invalidItemIds)
        {
            if (invalidItemIds.Any())
            {
                var ex = new DataValidationException(
                    DataValidationErrors.RequiredValueNotFound,
                    "Sales line item could not be found. Try running product jobs and ensure item is assorted to current channel. See tracing log for detailed errors.");

                var formattedIds = invalidItemIds.Aggregate(
                    new StringBuilder("Items not found for item ids on transaction: "),
                    (sb, id) => sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "ItemId: {0}; ", id),
                    sb => sb.ToString());

                NetTracer.Error(ex, formattedIds);

                throw ex;
            }
        }

        private static void FilterDiscountsToExclusiveListAndNonExclusiveList(
            List<DiscountBase> possibleDiscounts,
            List<DiscountBase> possibleExclusiveDiscounts,
            List<DiscountBase> possibleNonExclusiveDiscounts)
        {
            // Fill in possibleExclusiveDiscounts and possibleNonExclusiveDiscounts.
            possibleExclusiveDiscounts.Clear();
            possibleNonExclusiveDiscounts.Clear();

            foreach (DiscountBase discount in possibleDiscounts)
            {
                if (discount.ConcurrencyMode == ConcurrencyMode.Exclusive)
                {
                    possibleExclusiveDiscounts.Add(discount);
                }
                else
                {
                    possibleNonExclusiveDiscounts.Add(discount);
                }
            }
        }

        private static void FillItemGroupIndexToCompoundedQuantityLookup(
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup,
            DiscountBase discount,
            int itemGroupIndex,
            decimal quantity)
        {
            if (discount.CanCompound)
            {
                // Build the lookup from itemGroupIndex to OfferId to Quantity.
                string offerId = discount.OfferId;
                Dictionary<string, decimal> compoundedOfferIdToQuantityLookup = null;
                if (itemGroupIndexToCompoundedOfferToQuantityLookup.TryGetValue(itemGroupIndex, out compoundedOfferIdToQuantityLookup))
                {
                    decimal existingQuantity = decimal.Zero;
                    if (compoundedOfferIdToQuantityLookup.TryGetValue(offerId, out existingQuantity))
                    {
                        compoundedOfferIdToQuantityLookup[offerId] = quantity + existingQuantity;
                    }
                    else
                    {
                        compoundedOfferIdToQuantityLookup.Add(offerId, quantity);
                    }
                }
                else
                {
                    compoundedOfferIdToQuantityLookup = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                    compoundedOfferIdToQuantityLookup.Add(offerId, quantity);
                    itemGroupIndexToCompoundedOfferToQuantityLookup.Add(itemGroupIndex, compoundedOfferIdToQuantityLookup);
                }
            }
        }

        private static void SetAppliedDiscountApplicationStackAndReduceRemainingQuantities(
            List<AppliedDiscountApplication> bestDiscountPath,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup)
        {
            appliedDiscountsStack.Clear();
            itemGroupIndexToCompoundedOfferToQuantityLookup.Clear();

            foreach (AppliedDiscountApplication appliedDiscountApplication in bestDiscountPath)
            {
                appliedDiscountsStack.Push(appliedDiscountApplication);
                foreach (KeyValuePair<int, decimal> pair in appliedDiscountApplication.ItemQuantities)
                {
                    int itemGroupIndex = pair.Key;
                    decimal quantity = pair.Value;

                    DiscountBase discount = appliedDiscountApplication.DiscountApplication.Discount;
                    string offerId = discount.OfferId;
                    if (discount.CanCompound)
                    {
                        FillItemGroupIndexToCompoundedQuantityLookup(
                            itemGroupIndexToCompoundedOfferToQuantityLookup,
                            appliedDiscountApplication.DiscountApplication.Discount,
                            itemGroupIndex,
                            quantity);
                    }
                    else
                    {
                        remainingQuantities[itemGroupIndex] -= quantity;
                        remainingQuantitiesForCompound[itemGroupIndex] -= quantity;
                    }
                }
            }

            foreach (KeyValuePair<int, Dictionary<string, decimal>> pair in itemGroupIndexToCompoundedOfferToQuantityLookup)
            {
                int itemGroupIndex = pair.Key;
                decimal highestQuantity = pair.Value.Max(p => p.Value);

                remainingQuantities[itemGroupIndex] -= highestQuantity;
            }
        }

        private bool ApplyNonOverlappingDiscountsWithBestDeal(
            List<DiscountBase> possibleDiscounts,
            SalesTransaction transaction,
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup,
            HashSet<int> itemsWithOverlappingDiscounts,
            HashSet<int> itemsWithOverlappingDiscountsCompoundedOnly,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue)
        {
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalculator.ApplyNonOverlappingDiscountsWithBestDeal", 1))
            {
                bool isCompoundedDiscountApplied = false;
                foreach (DiscountBase discount in possibleDiscounts)
                {
                    decimal[] remainingQuantitiesToApply = discount.CanCompound ? remainingQuantitiesForCompound : remainingQuantities;
                    IEnumerable<DiscountApplication> discountApplications = discount.GetDiscountApplicationsNonOverlappedWithBestDeal(
                        transaction,
                        discountableItemGroups,
                        remainingQuantitiesToApply,
                        this.priceContext,
                        appliedDiscountsStack,
                        itemsWithOverlappingDiscounts,
                        itemsWithOverlappingDiscountsCompoundedOnly);

                    this.ApplyStandaloneDiscountApplications(
                        discountApplications,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup,
                        ref bestDiscountPath,
                        ref bestDiscountValue);

                    if (discount is MixAndMatchDiscount && discountApplications.Any())
                    {
                        // Mix and match is one shot, i.e. we don't apply partially here.
                        discount.IsFinished = true;
                    }

                    if (discountApplications.Any())
                    {
                        discount.CleanupLookups();
                        if (discount.CanCompound)
                        {
                            isCompoundedDiscountApplied = true;
                        }

#if DEBUG
                        DebugSetQuantityAppliedOnSalesTransaction(
                            GetQuantityCountKeyForNonOverlappedBestDeal(discount.OfferId),
                            transaction,
                            bestDiscountPath,
                            discount);
#endif
                    }

                    if (!discount.IsFinished)
                    {
                        // Finish the discount if no more quantity available.
                        bool hasQuantityToDiscount = false;

                        foreach (KeyValuePair<int, HashSet<decimal>> pair in discount.ItemGroupIndexToDiscountLineNumberSetMap)
                        {
                            int itemGroupIndex = pair.Key;
                            decimal quantityToDiscount = discount.CanCompound ? remainingQuantitiesForCompound[itemGroupIndex] : remainingQuantities[itemGroupIndex];
                            if (quantityToDiscount > decimal.Zero)
                            {
                                hasQuantityToDiscount = true;
                                break;
                            }
                        }

                        if (!hasQuantityToDiscount)
                        {
                            discount.IsFinished = true;
                        }
                    }
                }

                RemoveFinishedDiscounts(possibleDiscounts);

                return isCompoundedDiscountApplied;
            }
        }

        private void ApplyNonOverlappingDiscountsOptimized(
            List<DiscountBase> possibleDiscounts,
            SalesTransaction transaction,
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup,
            HashSet<int> itemsWithOverlappingDiscounts,
            HashSet<int> itemsWithOverlappingDiscountsCompoundedOnly,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue)
        {
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalcuator.ApplyNonExclusiveNonOverlappingDiscountsOptimized", 1))
            {
                foreach (DiscountBase discount in possibleDiscounts)
                {
                    if (discount is MixAndMatchDiscount || discount is MultipleBuyDiscount)
                    {
                        if (discount.CanApplyStandalone(itemsWithOverlappingDiscounts, itemsWithOverlappingDiscountsCompoundedOnly))
                        {
                            bool isInterrupted = false;
                            DiscountApplication[] applications = discount.GetDiscountApplications(
                                                transaction,
                                                discountableItemGroups,
                                                discount.CanCompound ? remainingQuantities : remainingQuantitiesForCompound,
                                                this.priceContext,
                                                appliedDiscountsStack,
                                                itemsWithOverlappingDiscounts,
                                                out isInterrupted).ToArray();

                            if (!isInterrupted)
                            {
                                decimal discountValue = bestDiscountValue;

                                SetAppliedDiscountStackFromBestDiscountPath(bestDiscountPath, appliedDiscountsStack);

                                // Get the best path within the exclusive discounts
                                isInterrupted = this.CalculateBestDiscountApplications(
                                    discountableItemGroups,
                                    appliedDiscountsStack,
                                    ref bestDiscountPath,
                                    ref bestDiscountValue,
                                    applications,
                                    discountValue,
                                    remainingQuantities,
                                    remainingQuantitiesForCompound);
                            }

                            if (isInterrupted)
                            {
                                IEnumerable<DiscountApplication> discountApplications = discount.GetDiscountApplicationsFastMode(
                                    transaction,
                                    discountableItemGroups,
                                    discount.CanCompound ? remainingQuantities : remainingQuantitiesForCompound);

                                if (discountApplications.Any())
                                {
                                    foreach (DiscountApplication discountApplication in discountApplications)
                                    {
                                        if (discountApplication.ApplyStandalone)
                                        {
                                            this.ApplyStandaloneDiscountApplication(
                                                discountApplication,
                                                discountableItemGroups,
                                                appliedDiscountsStack,
                                                remainingQuantities,
                                                remainingQuantitiesForCompound,
                                                itemGroupIndexToCompoundedOfferToQuantityLookup,
                                                ref bestDiscountPath,
                                                ref bestDiscountValue);
                                        }
                                    }

#if DEBUG
                                    SetDebugDataOnTransaction(transaction, AppliedMarginalValueAlgorithmKey, true);
                                    SetDebugDataOnTransaction(transaction, GetAppliedMarginalValueAlgorithmKeyForDiscount(discount.OfferId), true);
#endif
                                }
                            }

#if DEBUG
                            SetDebugDataOnTransaction(transaction, StepCountKey, this.stepCount);
                            SetDebugDataOnTransaction(transaction, GetStepCountKeyForDiscount(discount.OfferId), this.stepCount);
                            DebugSetQuantityAppliedOnSalesTransaction(
                                GetQuantityCountKeyForNonOverlappedBestDeal(discount.OfferId),
                                transaction,
                                bestDiscountPath,
                                discount);
#endif

                            discount.IsFinished = true;
                        }
                    }
                }

                RemoveFinishedDiscounts(possibleDiscounts);
            }
        }

        private void ApplyOverlappingDiscountsOptimized(
            List<DiscountBase> possibleDiscounts,
            SalesTransaction transaction,
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup,
            HashSet<int> itemsWithOverlappingDiscounts,
            HashSet<int> itemsWithOverlappingDiscountsCompoundedOnly,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue)
        {
            if (possibleDiscounts.Count == 0)
            {
                return;
            }

            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalcuator.ApplyNonExclusiveOverlappingDiscountsOptimized", 1))
            {
                IEnumerable<OverlapppedDiscounts> overlappedDiscountsList = OverlapppedDiscounts.BuildOverlappedDiscountsGroup(possibleDiscounts);

#if DEBUG
                if (overlappedDiscountsList.Any())
                {
                    SetDebugDataOnTransaction(transaction, HasOverlappingDiscountKey, true);
                }
#endif

                foreach (OverlapppedDiscounts overlappedDiscounts in overlappedDiscountsList)
                {
                    if (this.TryOptimizeForOneMixAndMatchWithOneLineGroup(
                        transaction,
                        discountableItemGroups,
                        overlappedDiscounts,
                        appliedDiscountsStack,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup,
                        ref bestDiscountPath,
                        ref bestDiscountValue))
                    {
                        continue;
                    }

                    this.TryPartiallyOptimizeForOneMixAndMatchWithOneLineGroupLeastExpensive(
                        transaction,
                        discountableItemGroups,
                        overlappedDiscounts,
                        appliedDiscountsStack,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup,
                        ref bestDiscountPath,
                        ref bestDiscountValue);

                    // Offer discount can appear in multiple instances of overlappedDiscounts.
                    // We have to limit the quantities to only applicable item group indiced in the overlappedDiscounts.
                    decimal[] remainingQuantitiesForThisGroupOfOverlappedDiscountsOnly = new decimal[remainingQuantities.Length];
                    decimal[] remainingQuantitiesForCompoundForThisGroupOfOverlappedDiscountsOnly = new decimal[remainingQuantities.Length];
                    foreach (int itemGroupIndex in overlappedDiscounts.CoveredItemGroupIndexSet)
                    {
                        remainingQuantitiesForThisGroupOfOverlappedDiscountsOnly[itemGroupIndex] = remainingQuantities[itemGroupIndex];
                        remainingQuantitiesForCompoundForThisGroupOfOverlappedDiscountsOnly[itemGroupIndex] = remainingQuantitiesForCompound[itemGroupIndex];
                    }

                    // Try best price algorithm first, if it's interrupted for taking too many steps, switch to marginal-value algorithm.
                    bool isInterrupted = false;

                    List<DiscountBase> discountsToApply = new List<DiscountBase>(overlappedDiscounts.MixAndMatchAndQuantityDiscounts.Values);
                    discountsToApply.AddRange(overlappedDiscounts.OfferDiscounts.Values);

                    List<DiscountApplication> discountApplicationList = new List<DiscountApplication>();

                    foreach (DiscountBase discount in discountsToApply)
                    {
                        bool isInterruptedForDiscount = false;
                        discountApplicationList.AddRange(discount.GetDiscountApplications(
                                                transaction,
                                                discountableItemGroups,
                                                discount.CanCompound ? remainingQuantitiesForCompoundForThisGroupOfOverlappedDiscountsOnly : remainingQuantitiesForThisGroupOfOverlappedDiscountsOnly,
                                                this.priceContext,
                                                appliedDiscountsStack,
                                                itemsWithOverlappingDiscounts,
                                                out isInterruptedForDiscount));

                        if (isInterruptedForDiscount || this.priceContext.ExceedsMaxBestDealAlgorithmStepCount(discountApplicationList.Count))
                        {
#if DEBUG
                            SetDebugDataOnTransaction(transaction, HasTooManyDiscountApplicationsKey, true);
#endif
                            isInterrupted = true;
                            break;
                        }
                    }

                    if (!isInterrupted)
                    {
                        DiscountApplication[] nonExclusiveDiscountApplications = discountApplicationList
                                                    .OrderBy(p => p.Discount.ConcurrencyMode)
                                                    .ThenByDescending(p => p.SortIndex)
                                                    .ThenByDescending(p => p.SortValue)
                                                    .ToArray();

                        // When applying the discount, we still use original remainingQuantities and remainingQuantitiesForCompound
                        decimal discountValue = bestDiscountValue;

                        SetAppliedDiscountStackFromBestDiscountPath(bestDiscountPath, appliedDiscountsStack);

                        // Get the best path within the exclusive discounts
                        isInterrupted = this.CalculateBestDiscountApplications(
                            discountableItemGroups,
                            appliedDiscountsStack,
                            ref bestDiscountPath,
                            ref bestDiscountValue,
                            nonExclusiveDiscountApplications,
                            discountValue,
                            remainingQuantities,
                            remainingQuantitiesForCompound);

#if DEBUG
                        // This doesn't handle multiple overlapped groups, but we can live with it (for test).
                        SetDebugDataOnTransaction(transaction, StepCountKey, this.stepCount);
#endif
                    }

                    if (isInterrupted)
                    {
#if DEBUG
                        SetDebugDataOnTransaction(transaction, AppliedMarginalValueAlgorithmKey, true);
#endif

                        DiscountBase[] discountsSorted = overlappedDiscounts.GetSortedDiscountsToApplyInFastMode(
                            discountableItemGroups,
                            remainingQuantitiesForThisGroupOfOverlappedDiscountsOnly,
                            remainingQuantitiesForCompoundForThisGroupOfOverlappedDiscountsOnly,
                            itemsWithOverlappingDiscounts,
                            itemsWithOverlappingDiscountsCompoundedOnly);

                        for (int i = 0; i < discountsSorted.Length; i++)
                        {
                            DiscountBase discount = discountsSorted[i];

                            // Use remaining quantities only from the covered group to get discount applications.
                            IEnumerable<DiscountApplication> discountApplications = discount.GetDiscountApplicationsFastMode(
                                transaction,
                                discountableItemGroups,
                                discount.CanCompound ? remainingQuantitiesForCompoundForThisGroupOfOverlappedDiscountsOnly : remainingQuantitiesForThisGroupOfOverlappedDiscountsOnly);

                            if (discountApplications.Any())
                            {
                                // Apply the discount applications using remaining quantities for the whole transaction.
                                this.ApplyStandaloneDiscountApplications(
                                    discountApplications,
                                    discountableItemGroups,
                                    appliedDiscountsStack,
                                    remainingQuantities,
                                    remainingQuantitiesForCompound,
                                    itemGroupIndexToCompoundedOfferToQuantityLookup,
                                    ref bestDiscountPath,
                                    ref bestDiscountValue);

                                // Reset remaining quantities from the covered group.
                                foreach (int itemGroupIndex in overlappedDiscounts.CoveredItemGroupIndexSet)
                                {
                                    remainingQuantitiesForThisGroupOfOverlappedDiscountsOnly[itemGroupIndex] = remainingQuantities[itemGroupIndex];
                                    remainingQuantitiesForCompoundForThisGroupOfOverlappedDiscountsOnly[itemGroupIndex] = remainingQuantitiesForCompound[itemGroupIndex];
                                }
                            }

                            discount.CleanupLookups();

                            // A discount offer may cover multiple overlapped discount groups.
                            if (discount is MixAndMatchDiscount || discount is MultipleBuyDiscount)
                            {
                                discount.IsFinished = true;
                            }
                        }
                    }
                }
            }
        }

        private void ApplyStandaloneDiscountApplications(
            IEnumerable<DiscountApplication> discountApplications,
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue)
        {
            foreach (DiscountApplication discountApplication in discountApplications)
            {
                if (discountApplication.ApplyStandalone)
                {
                    this.ApplyStandaloneDiscountApplication(
                        discountApplication,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup,
                        ref bestDiscountPath,
                        ref bestDiscountValue);
                }
            }
        }

        private void ApplyStandaloneDiscountApplication(
            DiscountApplication discountApplication,
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue)
        {
            AppliedDiscountApplication newAppliedDiscountApplication = discountApplication.Apply(
                discountableItemGroups,
                discountApplication.Discount.CanCompound ? remainingQuantitiesForCompound : remainingQuantities,
                appliedDiscountsStack,
                this.priceContext);

            if (newAppliedDiscountApplication != null)
            {
                bestDiscountValue += newAppliedDiscountApplication.Value;
                bestDiscountPath.Add(newAppliedDiscountApplication);
                appliedDiscountsStack.Push(newAppliedDiscountApplication);

                FixRemainingQuantitiesAfterApplyingDiscountApplication(
                    newAppliedDiscountApplication,
                    remainingQuantities,
                    remainingQuantitiesForCompound,
                    itemGroupIndexToCompoundedOfferToQuantityLookup);
            }
        }

        private bool TryOptimizeForOneMixAndMatchWithOneLineGroup(
            SalesTransaction transaction,
            DiscountableItemGroup[] discountableItemGroups,
            OverlapppedDiscounts overlappedDiscounts,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue)
        {
            Dictionary<int, decimal> mixAndMatchRelativeValueLookup = new Dictionary<int, decimal>();
            Dictionary<int, OfferDiscount> simpleDiscountOfferLookup = new Dictionary<int, OfferDiscount>();

            bool isOptimized = false;
            if (overlappedDiscounts.IsOkayForMixAndMatchOneLineGroupOptimizationAndFillupValueLookups(
                mixAndMatchRelativeValueLookup,
                simpleDiscountOfferLookup,
                discountableItemGroups,
                remainingQuantities))
            {
                // Algorithm: (say mix and match buy 3 items for $10.
                // 1. For each item with quantity 3, calculate relative value of mix and match against discount offer: M(AAA) - 3xS(A)
                //    See IsOkayForMixAndMatchOneLineGroupOptimizationAndFillupValueLookups
                // 2. Order items by relative values
                // 3. Loop through items order by relative values descending, with quantity 3 in a group
                //    if sum(relative value) for items in the group is positive, then apply mix and match discount,
                //    else stop.
                // 4. Apply discount offers for all the remaining items.
                MixAndMatchDiscount mixAndMatchDiscount = overlappedDiscounts.MixAndMatchAndQuantityDiscounts.First().Value as MixAndMatchDiscount;

#if DEBUG
                SetDebugDataOnTransaction(transaction, RelativePriceDictionaryKey, mixAndMatchRelativeValueLookup);
#endif

                List<DiscountApplication> discountApplicationsForMixAndMatch = new List<DiscountApplication>();
                mixAndMatchDiscount.GetDiscountApplicationsSequentiallyOptimizedForOneLineGroup(
                    discountApplicationsForMixAndMatch,
                    transaction,
                    discountableItemGroups,
                    mixAndMatchRelativeValueLookup,
                    remainingQuantities);

                if (discountApplicationsForMixAndMatch.Count > 0)
                {
                    this.ApplyStandaloneDiscountApplications(
                        discountApplicationsForMixAndMatch,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup,
                        ref bestDiscountPath,
                        ref bestDiscountValue);

                    mixAndMatchDiscount.IsFinished = true;
                }

                List<DiscountApplication> discountApplicationsForSimpleDiscounts = new List<DiscountApplication>();
                foreach (KeyValuePair<int, decimal> pair in mixAndMatchRelativeValueLookup)
                {
                    int itemGroupIndex = pair.Key;
                    decimal quantity = remainingQuantities[itemGroupIndex];
                    if (quantity > decimal.Zero)
                    {
                        OfferDiscount offerDiscount = null;
                        if (simpleDiscountOfferLookup.TryGetValue(itemGroupIndex, out offerDiscount))
                        {
                            offerDiscount.GetDiscountApplicationHonorQuantityForOneItem(
                                discountApplicationsForSimpleDiscounts,
                                itemGroupIndex,
                                transaction,
                                discountableItemGroups,
                                quantity);
                        }
                    }
                }

                if (discountApplicationsForSimpleDiscounts.Count > 0)
                {
                    this.ApplyStandaloneDiscountApplications(
                        discountApplicationsForSimpleDiscounts,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup,
                        ref bestDiscountPath,
                        ref bestDiscountValue);
                }

                isOptimized = true;

#if DEBUG
                SetDebugDataOnTransaction(transaction, IsOptimizedMixMatchOneLineGroupKey, true);
#endif
            }

            return isOptimized;
        }

        private bool TryPartiallyOptimizeForOneMixAndMatchWithOneLineGroupLeastExpensive(
            SalesTransaction transaction,
            DiscountableItemGroup[] discountableItemGroups,
            OverlapppedDiscounts overlappedDiscounts,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue)
        {
            // Algorithm: (say mix and match least expensive: buy 2 items get 1 50% off.
            // 1. For each item with quantity 3, calculate relative value of mix and match against discount offer: M(AAA) - 3xS(A)
            //    See IsOkayForMixAndMatchLeastExpensiveOneLineGroupPartialOptimizationAndFillupValueLookups
            // 2. Group items by relative and price and order the group by relative price, in consolidatedListOfItemsWithSamePriceAndRelativeValuesDescending.
            //    See IsOkayForMixAndMatchLeastExpensiveOneLineGroupPartialOptimizationAndFillupValueLookups
            // 3. Loop through item groups order by relative values descending.
            //    if relative price is positive, then apply mix and match for them, until total quantity remaining for them goes under or equal to 4,
            //    else (i.e. relative price is zero or negative), then apply simple discounts for them, until total quantity remaining form them goes under or equal to 2.
            Dictionary<int, decimal> mixAndMatchRelativeValueLookup = new Dictionary<int, decimal>();
            List<int> itemGroupIndexListSortedByRelativePriceDescending = new List<int>();
            List<HashSet<int>> consolidatedListOfItemsWithSamePriceAndRelativeValuesDescending = new List<HashSet<int>>();
            Dictionary<int, OfferDiscount> simpleDiscountOfferLookup = new Dictionary<int, OfferDiscount>();

            bool isPartiallyOptimized = false;
            if (overlappedDiscounts.IsOkayForMixAndMatchLeastExpensiveOneLineGroupPartialOptimizationAndFillupValueLookups(
                mixAndMatchRelativeValueLookup,
                itemGroupIndexListSortedByRelativePriceDescending,
                consolidatedListOfItemsWithSamePriceAndRelativeValuesDescending,
                simpleDiscountOfferLookup,
                discountableItemGroups,
                remainingQuantities))
            {
#if DEBUG
                SetDebugDataOnTransaction(transaction, RelativePriceDictionaryKey, mixAndMatchRelativeValueLookup);
#endif

                MixAndMatchDiscount mixAndMatchDiscount = overlappedDiscounts.MixAndMatchAndQuantityDiscounts.First().Value as MixAndMatchDiscount;

                List<DiscountApplication> discountApplicationsForMixAndMatch = new List<DiscountApplication>();
                mixAndMatchDiscount.GetDiscountApplicationsPartiallyOptimizedForOneLineGroupLeastExpensive(
                    discountApplicationsForMixAndMatch,
                    transaction,
                    discountableItemGroups,
                    mixAndMatchRelativeValueLookup,
                    consolidatedListOfItemsWithSamePriceAndRelativeValuesDescending,
                    remainingQuantities);

                if (discountApplicationsForMixAndMatch.Count > 0)
                {
                    this.ApplyStandaloneDiscountApplications(
                        discountApplicationsForMixAndMatch,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup,
                        ref bestDiscountPath,
                        ref bestDiscountValue);
                }

                List<DiscountApplication> discountApplicationsForSimpleDiscounts = new List<DiscountApplication>();

                // Starting from the worse value;
                int numberOfItemsNeededForMixAndMatch = mixAndMatchDiscount.LineGroupToNumberOfItemsMap.First().Value;
                for (int indexForConsolidatedList = consolidatedListOfItemsWithSamePriceAndRelativeValuesDescending.Count - 1; indexForConsolidatedList >= 0; indexForConsolidatedList--)
                {
                    HashSet<int> itemGroupIndexSetWithSameRelativePriceAndPrice = consolidatedListOfItemsWithSamePriceAndRelativeValuesDescending[indexForConsolidatedList];
                    int itemGroupIndexFirst = itemGroupIndexSetWithSameRelativePriceAndPrice.First();
                    decimal relativeValue = decimal.Zero;
                    decimal quantityToApply = decimal.Zero;
                    if (mixAndMatchRelativeValueLookup.TryGetValue(itemGroupIndexFirst, out relativeValue))
                    {
                        if (relativeValue <= decimal.Zero)
                        {
                            decimal totalQuantity = itemGroupIndexSetWithSameRelativePriceAndPrice.Sum(p => remainingQuantities[p]);
                            decimal remainder = totalQuantity % numberOfItemsNeededForMixAndMatch;

                            quantityToApply = totalQuantity - remainder;
                        }
                    }

                    if (quantityToApply > decimal.Zero)
                    {
                        // Multiple items share the same price and relative price.
                        foreach (int itemGroupIndex in itemGroupIndexSetWithSameRelativePriceAndPrice)
                        {
                            decimal quantityAvailable = remainingQuantities[itemGroupIndex];
                            decimal quantityUsed = Math.Min(quantityAvailable, quantityToApply);
                            if (quantityUsed > decimal.Zero)
                            {
                                OfferDiscount offerDiscount = null;
                                if (simpleDiscountOfferLookup.TryGetValue(itemGroupIndex, out offerDiscount))
                                {
                                    offerDiscount.GetDiscountApplicationHonorQuantityForOneItem(
                                        discountApplicationsForSimpleDiscounts,
                                        itemGroupIndex,
                                        transaction,
                                        discountableItemGroups,
                                        quantityUsed);
                                }
                            }

                            quantityToApply -= quantityUsed;

                            if (quantityToApply <= decimal.Zero)
                            {
                                break;
                            }
                        }
                    }
                }

                if (discountApplicationsForSimpleDiscounts.Count > 0)
                {
                    this.ApplyStandaloneDiscountApplications(
                        discountApplicationsForSimpleDiscounts,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup,
                        ref bestDiscountPath,
                        ref bestDiscountValue);
                }

                isPartiallyOptimized = true;

#if DEBUG
                SetDebugDataOnTransaction(transaction, IsPartiallyOptimizedMixMatchOneLineGroupKey, true);
                SetDebugDataOnTransaction(transaction, QuantitiesAfterPartiallyOptimizedMixMatchOneLineGroupKey, remainingQuantities.Clone());
#endif
            }

            return isPartiallyOptimized;
        }

        /// <summary>
        /// Calculates the best path for application of the available discounts.
        /// </summary>
        /// <param name="discountableItemGroups">The discountable items on the transaction.</param>
        /// <param name="appliedDiscountsStack">The previously applied discounts.</param>
        /// <param name="bestDiscountPath">The current best discount path.</param>
        /// <param name="bestDiscountValue">The current best discount value.</param>
        /// <param name="possibleDiscountApplications">The set of possible discount applications.</param>
        /// <param name="discountValue">The current value of this path.</param>
        /// <param name="remainingQuantities">The remaining quantities of each item in the discountableItemGroups parameter.</param>
        /// <param name="remainingQuantitiesForCoumpound">The remaining quantities for compound.</param>
        /// <returns>true if finished, false otherwise.</returns>
        private bool CalculateBestDiscountApplications(
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue,
            DiscountApplication[] possibleDiscountApplications,
            decimal discountValue,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCoumpound)
        {
#if DEBUG
            DateTime startDateTime = DateTime.UtcNow;
#endif

            int nextIndex = 0;
            BitSet remainingApplications = new BitSet((uint)possibleDiscountApplications.Length, true);
            BitSet[] availableItemDiscounts = new BitSet[discountableItemGroups.Length];

            PrepareAvailableItemDiscountBitSes(availableItemDiscounts, possibleDiscountApplications);

            int numberOfTimesApplied = 1;

            decimal bestDiscountValueHere = decimal.Zero;

            int stepCountForBestDealAlgorithm = 0;
            bool isInterrupted = false;

            // When interrupted, we need to keep the original quantities.
            decimal[] remainingQuantitiesOriginal = remainingQuantities;
            decimal[] remainingQuantitiesForCoumpoundOriginal = remainingQuantitiesForCoumpound;
            decimal[] remainingQuantitiesOriginalCopy = (decimal[])remainingQuantities.Clone();
            decimal[] remainingQuantitiesForCoumpoundOriginalCopy = (decimal[])remainingQuantitiesForCoumpound.Clone();
            List<AppliedDiscountApplication> bestDiscountPathOriginal = new List<AppliedDiscountApplication>(bestDiscountPath);

            if (possibleDiscountApplications.Length == 0)
            {
                return isInterrupted;
            }

            Stack<DiscountApplicationState> discountApplicationStateStack = new Stack<DiscountApplicationState>();
            bool isThreshold = possibleDiscountApplications[0].Discount.PeriodicDiscountType == PeriodicDiscountOfferType.Threshold;

            while (nextIndex != InvalidIndex)
            {
                // Couldn't finished in max number of steps allowed. Will switch to marginal-value backup algorithm.
                if (!isThreshold && this.priceContext.ExceedsMaxBestDealAlgorithmStepCount(stepCountForBestDealAlgorithm))
                {
                    isInterrupted = true;
                    break;
                }

                stepCountForBestDealAlgorithm++;

                // Get the value of this application.  If the value is zero (threshold discounts could do this), do not apply this discount, move to the next index.
                DiscountApplication discountApplication = possibleDiscountApplications[nextIndex];
                AppliedDiscountApplication appliedDiscountApplication = discountApplication.Apply(
                    discountableItemGroups,
                    discountApplication.Discount.CanCompound ? remainingQuantitiesForCoumpound : remainingQuantities,
                    appliedDiscountsStack,
                    this.priceContext);

                if (appliedDiscountApplication == null)
                {
                    remainingApplications[nextIndex] = false;
                }
                else
                {
                    decimal thisAmount = appliedDiscountApplication.Value;

                    // Before we start processing a discount, we need to save the current state for when we pop back up.
                    discountApplicationStateStack.Push(new DiscountApplicationState()
                    {
                        Value = discountValue,
                        AppliedDiscountApplication = nextIndex,
                        RemainingApplications = new BitSet(remainingApplications),
                        RemainingQuantities = (decimal[])remainingQuantities.Clone(),
                        RemainingQuantitiesForCompound = (decimal[])remainingQuantitiesForCoumpound.Clone(),
                        NumberOfTimesApplied = numberOfTimesApplied
                    });

                    // Start processing this specific discount application.
                    discountValue += thisAmount;

                    // Add the application to the applied discounts stack
                    appliedDiscountsStack.Push(appliedDiscountApplication);

                    // We can't rely on FixRemainingQuantitiesAfterApplyingDiscountApplication,
                    // because itemGroupIndexToCompoundedOfferToQuantityLookup is not reliable, when it goes
                    // back and forth, trying all permutations to get the best deal.
                    // Remove the quantities affected by this discount from the cart.
                    if (!discountApplication.Discount.CanCompound)
                    {
                        GetRemainingApplicationsForNonCompoundedDiscount(
                            possibleDiscountApplications,
                            appliedDiscountApplication,
                            nextIndex,
                            remainingQuantities,
                            remainingQuantitiesForCoumpound,
                            ref remainingApplications,
                            availableItemDiscounts);
                    }
                    else
                    {
                        GetRemainingApplicationsForCompoundedDiscount(
                            appliedDiscountsStack,
                            possibleDiscountApplications,
                            nextIndex,
                            remainingQuantitiesForCoumpound,
                            ref remainingApplications);
                    }

                    // If applying the current discount again would be more than the number of times this discount can be applied, 
                    // the current discount should be removed from the possible discounts.
                    if (possibleDiscountApplications[nextIndex].NumberOfTimesApplicable != DiscountBase.UnlimitedNumberOfTimesApplicable
                        && (numberOfTimesApplied + 1) > possibleDiscountApplications[nextIndex].NumberOfTimesApplicable)
                    {
                        remainingApplications[nextIndex] = false;
                    }

#if DEBUG
                    this.WriteDebugInfoForPath(DebugLogHeader.Step, thisAmount, discountValue, appliedDiscountsStack, discountApplicationStateStack, nextIndex);
#endif
                }

                // We now have applied this discount and have determined which other discounts can apply (including itself), so we should continue processing those.
                // If none are left, then we should check the value against the previous best-known value and replace it if needed.
                bool discountsRemain = false;
                int newIndex = InvalidIndex;

                // Find the next available discount.
                for (int x = nextIndex; x < remainingApplications.Length; x++)
                {
                    if (remainingApplications[x])
                    {
                        newIndex = x;
                        discountsRemain = true;
                        break;
                    }
                }

                if (discountsRemain)
                {
                    // Reset the next index to the next available application found in the step above.
                    if (nextIndex == newIndex)
                    {
                        numberOfTimesApplied++;
                    }
                    else
                    {
                        nextIndex = newIndex;
                        numberOfTimesApplied = 1;
                    }
                }
                else
                {
#if DEBUG
                    this.WriteDebugInfoForPath(DebugLogHeader.Path, 0, discountValue, appliedDiscountsStack, discountApplicationStateStack, nextIndex);
#endif

                    // No remaining discounts to process, check the value of this path and pop back up.
                    if (discountValue > bestDiscountValueHere)
                    {
                        bestDiscountValueHere = discountValue;
                        bestDiscountPath = appliedDiscountsStack.Reverse().ToList();
                    }

                    // Set the nextIndex, just in case we will not be popping back up (this will be -1 in that case).
                    nextIndex = newIndex;

                    while (discountApplicationStateStack.Count > 0 && newIndex == InvalidIndex)
                    {
                        DiscountApplicationState discountApplicationState = discountApplicationStateStack.Pop();
                        appliedDiscountsStack.Pop();
                        remainingQuantities = discountApplicationState.RemainingQuantities;
                        remainingQuantitiesForCoumpound = discountApplicationState.RemainingQuantitiesForCompound;
                        remainingApplications = discountApplicationState.RemainingApplications;
                        discountValue = discountApplicationState.Value;

                        // All paths for that index should have been covered to this point, start at the next index value (otherwise this would be an infinite loop).
                        // If this index is a compounding discount, continue up the stack, since there are no alternate paths with compounding discounts
                        // except for the possibility of the same offer ID for compounding having multiple possible applications.
                        if (!possibleDiscountApplications[discountApplicationState.AppliedDiscountApplication].Discount.CanCompound
                            || possibleDiscountApplications.Skip(discountApplicationState.AppliedDiscountApplication + 1).Any(p => !p.CanCompound(possibleDiscountApplications[discountApplicationState.AppliedDiscountApplication]))
                            || possibleDiscountApplications[discountApplicationState.AppliedDiscountApplication].Discount.PeriodicDiscountType == PeriodicDiscountOfferType.Threshold)
                        {
                            for (int x = discountApplicationState.AppliedDiscountApplication + 1; x < remainingApplications.Length; x++)
                            {
                                if (remainingApplications[x])
                                {
                                    newIndex = x;
                                    break;
                                }
                            }
                        }

                        nextIndex = newIndex;
                    }
                }
            }

            if (isInterrupted)
            {
                // Restore best discount path and original quantities when interrupted.
                for (int i = 0; i < remainingQuantities.Length; i++)
                {
                    bestDiscountPath.Clear();
                    bestDiscountPath.AddRange(bestDiscountPathOriginal);
                    remainingQuantitiesOriginal[i] = remainingQuantitiesOriginalCopy[i];
                    remainingQuantitiesForCoumpoundOriginal[i] = remainingQuantitiesForCoumpoundOriginalCopy[i];
                    SetAppliedDiscountStackFromBestDiscountPath(bestDiscountPath, appliedDiscountsStack);
                }
            }
            else
            {
                bestDiscountValue += bestDiscountValueHere;
            }

#if DEBUG
            this.WriteDebugInfoSummary(startDateTime);
#endif

            return isInterrupted;
        }

        /// <summary>
        /// Calculates and applies the best path for discounts on a transaction and a set of discountable item groups.
        /// </summary>
        /// <param name="transaction">The current transaction to calculate discounts for.</param>
        /// <param name="discountableItemGroups">The groups of discountable sales lines on the transaction.</param>
        /// <param name="isReturn">True if it's return.</param>
        private void CalculateAndApplyBestDiscounts(SalesTransaction transaction, DiscountableItemGroup[] discountableItemGroups, bool isReturn)
        {
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalcuator.CalculateAndApplyBestDiscounts"))
            {
                // Step 0: Set up optimization: for each discount, prepare discount line number to item group index set lookup, and item group idex to discount line number set lookup.
                this.SetupOptimization(discountableItemGroups);

                Stack<AppliedDiscountApplication> appliedDiscountsStack = new Stack<AppliedDiscountApplication>();
                List<AppliedDiscountApplication> bestDiscountPath = new List<AppliedDiscountApplication>();
                decimal bestDiscountValue = 0.0M;
                decimal[] originalQuantities = discountableItemGroups.Select(p => p.Quantity).ToArray();
                decimal[] remainingQuantities = (decimal[])originalQuantities.Clone();
                decimal[] remainingQuantitiesForCompound = (decimal[])originalQuantities.Clone();
                Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup = new Dictionary<int, Dictionary<string, decimal>>();

                // Step 1: Process non threshold discounts.
                List<DiscountBase> possibleNonThresholdDiscounts = this.GetPossibleDiscountsForLineItems(
                    transaction,
                    this.allPriceGroups,
                    this.currencyCode,
                    isReturn,
                    this.priceContext,
                    remainingQuantities,
                    remainingQuantitiesForCompound,
                    isThreshold: false);
                decimal discountValue = decimal.Zero;
                bool resetRemainingQuantities = false;

                List<DiscountBase> possibleExclusiveDiscounts = new List<DiscountBase>();
                List<DiscountBase> possibleNonExclusiveDiscounts = new List<DiscountBase>();
                FilterDiscountsToExclusiveListAndNonExclusiveList(
                    possibleNonThresholdDiscounts,
                    possibleExclusiveDiscounts,
                    possibleNonExclusiveDiscounts);

                // Step 1.1 Exclusive non-threshold.
                if (possibleExclusiveDiscounts.Any())
                {
                    if (resetRemainingQuantities)
                    {
                        remainingQuantities = (decimal[])originalQuantities.Clone();
                        remainingQuantitiesForCompound = (decimal[])originalQuantities.Clone();
                        SetAppliedDiscountApplicationStackAndReduceRemainingQuantities(
                            bestDiscountPath,
                            appliedDiscountsStack,
                            remainingQuantities,
                            remainingQuantitiesForCompound,
                            itemGroupIndexToCompoundedOfferToQuantityLookup);
                    }

                    this.CalculateNonThresholdDiscounts(
                        transaction,
                        possibleExclusiveDiscounts,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        ref bestDiscountPath,
                        ref bestDiscountValue,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup);

                    this.GenerateDiscountLines(bestDiscountPath, discountableItemGroups);
                    discountValue = bestDiscountValue;
                    resetRemainingQuantities = true;
                }

                // Step 1.2 Non exclusive non-threshold.
                if (possibleNonExclusiveDiscounts.Any())
                {
                    if (resetRemainingQuantities)
                    {
                        remainingQuantities = (decimal[])originalQuantities.Clone();
                        remainingQuantitiesForCompound = (decimal[])originalQuantities.Clone();
                        SetAppliedDiscountApplicationStackAndReduceRemainingQuantities(
                            bestDiscountPath,
                            appliedDiscountsStack,
                            remainingQuantities,
                            remainingQuantitiesForCompound,
                            itemGroupIndexToCompoundedOfferToQuantityLookup);
                    }

                    this.CalculateNonThresholdDiscounts(
                        transaction,
                        possibleNonExclusiveDiscounts,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        ref bestDiscountPath,
                        ref bestDiscountValue,
                        remainingQuantities,
                        remainingQuantitiesForCompound,
                        itemGroupIndexToCompoundedOfferToQuantityLookup);

                    this.GenerateDiscountLines(bestDiscountPath, discountableItemGroups);
                    discountValue = bestDiscountValue;
                    resetRemainingQuantities = true;
                }

                // The last one of non-threshold discounts may not get anything.
                // We need to reset remaining quantities for compounded to start threshold discount calculation.
                remainingQuantities = (decimal[])originalQuantities.Clone();
                remainingQuantitiesForCompound = (decimal[])originalQuantities.Clone();
                SetAppliedDiscountApplicationStackAndReduceRemainingQuantities(
                    bestDiscountPath,
                    appliedDiscountsStack,
                    remainingQuantities,
                    remainingQuantitiesForCompound,
                    itemGroupIndexToCompoundedOfferToQuantityLookup);
                resetRemainingQuantities = false;

                // Step 2 Process threshold discounts.
                List<DiscountBase> possibleThresholdDiscounts = this.GetPossibleDiscountsForLineItems(
                    transaction,
                    this.allPriceGroups,
                    this.currencyCode,
                    isReturn,
                    this.priceContext,
                    remainingQuantities,
                    remainingQuantitiesForCompound,
                    isThreshold: true);

                possibleExclusiveDiscounts.Clear();
                possibleNonExclusiveDiscounts.Clear();
                FilterDiscountsToExclusiveListAndNonExclusiveList(
                    possibleThresholdDiscounts,
                    possibleExclusiveDiscounts,
                    possibleNonExclusiveDiscounts);

                // Step 2.1 Exclusive threshold discounts.
                if (possibleExclusiveDiscounts.Any())
                {
                    if (resetRemainingQuantities)
                    {
                        remainingQuantities = (decimal[])originalQuantities.Clone();
                        remainingQuantitiesForCompound = (decimal[])originalQuantities.Clone();
                        SetAppliedDiscountApplicationStackAndReduceRemainingQuantities(
                            bestDiscountPath,
                            appliedDiscountsStack,
                            remainingQuantities,
                            remainingQuantitiesForCompound,
                            itemGroupIndexToCompoundedOfferToQuantityLookup);
                    }

                    this.CalculateExclusiveThresholdDiscounts(
                        transaction,
                        possibleExclusiveDiscounts,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        ref bestDiscountPath,
                        ref bestDiscountValue,
                        discountValue,
                        remainingQuantities,
                        remainingQuantitiesForCompound);

                    this.GenerateDiscountLines(bestDiscountPath, discountableItemGroups);
                    discountValue = bestDiscountValue;
                    resetRemainingQuantities = true;
                }

                // Step 2.2 Non exclusive threshold discounts.
                if (possibleNonExclusiveDiscounts.Any())
                {
                    if (resetRemainingQuantities)
                    {
                        remainingQuantities = (decimal[])originalQuantities.Clone();
                        remainingQuantitiesForCompound = (decimal[])originalQuantities.Clone();
                        SetAppliedDiscountApplicationStackAndReduceRemainingQuantities(
                            bestDiscountPath,
                            appliedDiscountsStack,
                            remainingQuantities,
                            remainingQuantitiesForCompound,
                            itemGroupIndexToCompoundedOfferToQuantityLookup);
                    }

                    this.CalculateNonExclusiveThresholdDiscounts(
                        transaction,
                        possibleNonExclusiveDiscounts,
                        discountableItemGroups,
                        appliedDiscountsStack,
                        ref bestDiscountPath,
                        ref bestDiscountValue,
                        discountValue,
                        remainingQuantities,
                        remainingQuantitiesForCompound);

                    this.GenerateDiscountLines(bestDiscountPath, discountableItemGroups);
                    discountValue = bestDiscountValue;
                    resetRemainingQuantities = true;
                }

                using (SimpleProfiler p = new SimpleProfiler("DiscountCalcuator.CalculateAndApplyBestDiscounts.ApplyDiscountLines"))
                {
                    foreach (AppliedDiscountApplication appliedDiscountApplication in bestDiscountPath)
                    {
                        appliedDiscountApplication.Apply(discountableItemGroups);
                    }

                    // Apply discount lines to the groups, which may require splitting line items.
                    foreach (DiscountableItemGroup group in discountableItemGroups)
                    {
                        // Loop through the DiscountLineQuantities to apply the proper number, split compound and non-compound discounts.
                        group.ApplyDiscountLines(transaction, isReturn);
                    }
                }
            }
        }

        private void GenerateDiscountLines(
            List<AppliedDiscountApplication> bestDiscountPath,
            DiscountableItemGroup[] discountableItemGroups)
        {
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalcuator.GenerateDiscountLines", 1))
            {
                foreach (AppliedDiscountApplication currentApplied in bestDiscountPath)
                {
                    currentApplied.GenerateDiscountLines(discountableItemGroups, this.priceContext);
                }
            }
        }

        private void SetupOptimization(DiscountableItemGroup[] discountableItemGroups)
        {
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalculator.SetupOptimization"))
            {
                // Pre-optimization: for each discount, prepare discount line number to item group index set lookup, and item group idex to discount line number set lookup.
                // Overall, we calculate discounts twice, one for sales, one for return.
                this.offerIdToDiscountsLookup.Clear();
                foreach (KeyValuePair<long, List<DiscountBase>> pair in this.itemDiscountsLookup)
                {
                    foreach (DiscountBase discount in pair.Value)
                    {
                        if (!this.offerIdToDiscountsLookup.ContainsKey(discount.OfferId))
                        {
                            this.offerIdToDiscountsLookup.Add(discount.OfferId, discount);
                        }
                    }
                }

                foreach (KeyValuePair<string, DiscountBase> pair in this.offerIdToDiscountsLookup)
                {
                    pair.Value.InitializeAndPrepareDiscountLineNumberAndItemGroupIndexLookups(discountableItemGroups, this.priceContext);
                }
            }
        }

        /// <summary>
        /// Initializes the internal variables that hold all of the possible discounts.
        /// </summary>
        /// <param name="transaction">The sales transaction to initialize discounts for.</param>
        private void InitializeDiscounts(SalesTransaction transaction)
        {
            if (this.enableCache)
            {
                this.itemDiscountsLookup = RetailDiscountStore.GetProductOrVarintToDiscountMapFromCache(this.pricingDataManager, this.priceContext, transaction);
            }
            else
            {
                this.itemDiscountsLookup = RetailDiscountStore.GetProductOrVariantToDiscountMapLive(transaction, this.priceContext, this.pricingDataManager);
            }
        }

        /// <summary>
        /// Calculates non-threshold discounts for a transaction and discountable item groups.
        /// </summary>
        /// <param name="transaction">The current transaction.</param>
        /// <param name="possibleDiscounts">Possible discounts.</param>
        /// <param name="discountableItemGroups">The discountable items on the transaction.</param>
        /// <param name="appliedDiscountsStack">The previously applied discounts.</param>
        /// <param name="bestDiscountPath">The current best discount path.</param>
        /// <param name="bestDiscountValue">The current best discount value.</param>
        /// <param name="remainingQuantities">The remaining quantities of each item in the discountableItemGroups parameter.</param>
        /// <param name="remainingQuantitiesForCompound">The remaining quantities for compounded discounts.</param>
        /// <param name="itemGroupIndexToCompoundedOfferToQuantityLookup">Item group index to compounded offer to quantity lookup.</param>
        private void CalculateNonThresholdDiscounts(
            SalesTransaction transaction,
            List<DiscountBase> possibleDiscounts,
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup)
        {
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalcuator.CalculateNonThresholdDiscounts"))
            {
                if (!possibleDiscounts.Any())
                {
                    return;
                }

                HashSet<int> itemsWithOverlappingDiscounts = new HashSet<int>();
                HashSet<int> itemsWithOverlappingDiscountsCompoundedOnly = new HashSet<int>();
                Dictionary<int, List<DiscountBase>> itemGroupIndexToDiscountsLookup = new Dictionary<int, List<DiscountBase>>();
                this.OptimizeAndApplyNonOverlappedDiscountsBestDeal(
                    transaction,
                    discountableItemGroups,
                    appliedDiscountsStack,
                    ref bestDiscountPath,
                    ref bestDiscountValue,
                    remainingQuantities,
                    remainingQuantitiesForCompound,
                    itemGroupIndexToCompoundedOfferToQuantityLookup,
                    possibleDiscounts,
                    itemsWithOverlappingDiscounts,
                    itemsWithOverlappingDiscountsCompoundedOnly,
                    itemGroupIndexToDiscountsLookup);

                this.ApplyNonOverlappingDiscountsOptimized(
                    possibleDiscounts,
                    transaction,
                    discountableItemGroups,
                    appliedDiscountsStack,
                    remainingQuantities,
                    remainingQuantitiesForCompound,
                    itemGroupIndexToCompoundedOfferToQuantityLookup,
                    itemsWithOverlappingDiscounts,
                    itemsWithOverlappingDiscountsCompoundedOnly,
                    ref bestDiscountPath,
                    ref bestDiscountValue);

                this.ApplyOverlappingDiscountsOptimized(
                    possibleDiscounts,
                    transaction,
                    discountableItemGroups,
                    appliedDiscountsStack,
                    remainingQuantities,
                    remainingQuantitiesForCompound,
                    itemGroupIndexToCompoundedOfferToQuantityLookup,
                    itemsWithOverlappingDiscounts,
                    itemsWithOverlappingDiscountsCompoundedOnly,
                    ref bestDiscountPath,
                    ref bestDiscountValue);
            }
        }

        private void CalculateNonExclusiveThresholdDiscounts(
            SalesTransaction transaction,
            List<DiscountBase> possibleDiscounts,
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue,
            decimal discountValue,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound)
        {
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalcuator.CalculateNonExclusiveThresholdDiscounts"))
            {
                if (!possibleDiscounts.Any())
                {
                    return;
                }

                // itemsWithOverlappingDiscounts doesn't really matter for threshold.
                HashSet<int> itemsWithOverlappingDiscounts = new HashSet<int>();
                List<DiscountApplication> discountApplications = new List<DiscountApplication>();
                foreach (DiscountBase discount in possibleDiscounts)
                {
                    decimal[] quantitites = discount.CanCompound ? remainingQuantitiesForCompound : remainingQuantities;
                    bool isInterrupted = false;
                    IEnumerable<DiscountApplication> discountApplicationsForOne = discount.GetDiscountApplications(
                        transaction,
                        discountableItemGroups,
                        quantitites,
                        this.priceContext,
                        appliedDiscountsStack,
                        itemsWithOverlappingDiscounts,
                        out isInterrupted);

                    discountApplications.AddRange(discountApplicationsForOne);
                }

                DiscountApplication[] nonExclusiveDiscountApplications = discountApplications.OrderBy(p => p.Discount.ConcurrencyMode)
                                                                            .ThenByDescending(p => p.SortIndex)
                                                                            .ThenByDescending(p => p.SortValue)
                                                                            .ToArray();
#if DEBUG
                WriteDebugInfoForDiscountApplications("NonExclusiveThreshold", nonExclusiveDiscountApplications, discountableItemGroups);
#endif

                if (nonExclusiveDiscountApplications.Length > 0)
                {
                    SetAppliedDiscountStackFromBestDiscountPath(bestDiscountPath, appliedDiscountsStack);
                    
                    // Get the best path within the exclusive discounts
                    this.CalculateBestDiscountApplications(
                        discountableItemGroups,
                        appliedDiscountsStack,
                        ref bestDiscountPath,
                        ref bestDiscountValue,
                        nonExclusiveDiscountApplications,
                        discountValue,
                        remainingQuantities,
                        remainingQuantitiesForCompound);
                }
            }
        }

        private void CalculateExclusiveThresholdDiscounts(
            SalesTransaction transaction,
            List<DiscountBase> possibleDiscounts,
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue,
            decimal discountValue,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound)
        {
            using (SimpleProfiler profiler = new SimpleProfiler("DiscountCalcuator.CalculateExclusiveThresholdDiscounts"))
            {
                if (!possibleDiscounts.Any())
                {
                    return;
                }

                // itemsWithOverlappingDiscounts doesn't really matter for threshold.
                HashSet<int> itemsWithOverlappingDiscounts = new HashSet<int>();
                bool isInterrupted = false;
                DiscountApplication[] exclusiveDiscountApplications = possibleDiscounts
                                                                        .SelectMany(p => p.GetDiscountApplications(transaction, discountableItemGroups, remainingQuantities, this.priceContext, appliedDiscountsStack, itemsWithOverlappingDiscounts, out isInterrupted))
                                                                        .OrderByDescending(p => p.SortIndex)
                                                                        .ThenByDescending(p => p.SortValue)
                                                                        .ToArray();
#if DEBUG
                WriteDebugInfoForDiscountApplications("ExclusiveThreshold", exclusiveDiscountApplications, discountableItemGroups);
#endif

                // If any exist, start processing with the first one
                if (exclusiveDiscountApplications.Length > 0)
                {
                    SetAppliedDiscountStackFromBestDiscountPath(bestDiscountPath, appliedDiscountsStack);
                    
                    // Get the best path within the exclusive discounts
                    this.CalculateBestDiscountApplications(
                        discountableItemGroups,
                        appliedDiscountsStack,
                        ref bestDiscountPath,
                        ref bestDiscountValue,
                        exclusiveDiscountApplications,
                        discountValue,
                        remainingQuantities,
                        remainingQuantitiesForCompound);
                }
            }
        }

        private List<DiscountBase> GetPossibleDiscountsForLineItems(
            SalesTransaction transaction,
            IEnumerable<long> storePriceGroups,
            string currencyCode,
            bool isReturn,
            PriceContext priceContext,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            bool isThreshold)
        {
            List<DiscountBase> possibleDiscounts = new List<DiscountBase>();
            foreach (KeyValuePair<string, DiscountBase> pair in this.offerIdToDiscountsLookup)
            {
                DiscountBase discount = pair.Value;

                if ((isThreshold && discount.PeriodicDiscountType == PeriodicDiscountOfferType.Threshold) ||
                    (!isThreshold && discount.PeriodicDiscountType != PeriodicDiscountOfferType.Threshold))
                {
                    if (discount.CanDiscountApply(transaction, storePriceGroups, currencyCode, this.pricingDataManager, isReturn, priceContext))
                    {
                        foreach (int itemIndexGroup in pair.Value.ItemGroupIndexToDiscountLineNumberSetMap.Keys)
                        {
                            decimal[] quantities = discount.CanCompound ? remainingQuantitiesForCompound : remainingQuantities;
                            if (quantities[itemIndexGroup] > decimal.Zero)
                            {
                                possibleDiscounts.Add(pair.Value);
                                break;
                            }
                        }
                    }
                }
            }

            return possibleDiscounts;
        }

        private void OptimizeAndApplyNonOverlappedDiscountsBestDeal(
            SalesTransaction transaction,
            DiscountableItemGroup[] discountableItemGroups,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            ref List<AppliedDiscountApplication> bestDiscountPath,
            ref decimal bestDiscountValue,
            decimal[] remainingQuantities,
            decimal[] remainingQuantitiesForCompound,
            Dictionary<int, Dictionary<string, decimal>> itemGroupIndexToCompoundedOfferToQuantityLookup,
            List<DiscountBase> possibleDiscounts,
            HashSet<int> itemsWithOverlappingDiscounts,
            HashSet<int> itemsWithOverlappingDiscountsCompoundedOnly,
            Dictionary<int, List<DiscountBase>> itemGroupIndexToDiscountsLookup)
        {
            if (!possibleDiscounts.Any())
            {
                return;
            }

            BuildItemsWithOverlappingDiscounts(
                itemsWithOverlappingDiscounts,
                itemsWithOverlappingDiscountsCompoundedOnly,
                itemGroupIndexToDiscountsLookup,
                possibleDiscounts);

            // Step 1: pre-optimization and remove unqualified discounts.
            using (SimpleProfiler profilerPreOptimize = new SimpleProfiler("DiscountCalcuator.OptimizeAndApplyNonOverlappedDiscounts.PreOptimization"))
            {
                foreach (DiscountBase discount in possibleDiscounts)
                {
                    discount.PreOptimization(
                        discountableItemGroups,
                        discount.CanCompound ? remainingQuantitiesForCompound : remainingQuantities,
                        itemsWithOverlappingDiscounts,
                        itemsWithOverlappingDiscountsCompoundedOnly);
                }
            }

            if (RemoveFinishedDiscounts(possibleDiscounts))
            {
#if DEBUG
                SetDebugDataOnTransaction(transaction, RemovedUnqualifiedDiscountsKey, true);
#endif

                BuildItemsWithOverlappingDiscounts(
                    itemsWithOverlappingDiscounts,
                    itemsWithOverlappingDiscountsCompoundedOnly,
                    itemGroupIndexToDiscountsLookup,
                    possibleDiscounts);

                // If some discounts are removed, then we may optimize quantity discount further.
                foreach (DiscountBase discount in possibleDiscounts)
                {
                    if (discount is MultipleBuyDiscount)
                    {
                        discount.PreOptimization(
                            discountableItemGroups,
                            discount.CanCompound ? remainingQuantitiesForCompound : remainingQuantities,
                            itemsWithOverlappingDiscounts,
                            itemsWithOverlappingDiscountsCompoundedOnly);
                    }
                }
            }

#if DEBUG
            DiscountBase.DebugDiscounts("Optimized possible discounts", possibleDiscounts);
#endif

            // Step 2: reduce overlapped discount offers and quantity discounts per item.
            if (ReduceOverlappedOfferAndQuantityDiscountsPerItem(
                discountableItemGroups,
                remainingQuantities,
                itemGroupIndexToDiscountsLookup,
                itemsWithOverlappingDiscounts))
            {
                RemoveFinishedDiscounts(possibleDiscounts);

                BuildItemsWithOverlappingDiscounts(
                    itemsWithOverlappingDiscounts,
                    itemsWithOverlappingDiscountsCompoundedOnly,
                    itemGroupIndexToDiscountsLookup,
                    possibleDiscounts);
            }

#if DEBUG
            DiscountBase.DebugDiscounts("Reduced non-exclusive", possibleDiscounts);
#endif

            // Step 3: apply non-overlapping discounts with best deal.
            if (this.ApplyNonOverlappingDiscountsWithBestDeal(
                possibleDiscounts,
                transaction,
                discountableItemGroups,
                appliedDiscountsStack,
                remainingQuantities,
                remainingQuantitiesForCompound,
                itemGroupIndexToCompoundedOfferToQuantityLookup,
                itemsWithOverlappingDiscounts,
                itemsWithOverlappingDiscountsCompoundedOnly,
                ref bestDiscountPath,
                ref bestDiscountValue))
            {
                BuildItemsWithOverlappingDiscounts(
                    itemsWithOverlappingDiscounts,
                    itemsWithOverlappingDiscountsCompoundedOnly,
                    itemGroupIndexToDiscountsLookup,
                    possibleDiscounts);

                // One more time.
                // For example, we may finish off compounded quantity discount, now we can work on compounded mix and match.
                this.ApplyNonOverlappingDiscountsWithBestDeal(
                    possibleDiscounts,
                    transaction,
                    discountableItemGroups,
                    appliedDiscountsStack,
                    remainingQuantities,
                    remainingQuantitiesForCompound,
                    itemGroupIndexToCompoundedOfferToQuantityLookup,
                    itemsWithOverlappingDiscounts,
                    itemsWithOverlappingDiscountsCompoundedOnly,
                    ref bestDiscountPath,
                    ref bestDiscountValue);
            }

            BuildItemsWithOverlappingDiscounts(
                itemsWithOverlappingDiscounts,
                itemsWithOverlappingDiscountsCompoundedOnly,
                itemGroupIndexToDiscountsLookup,
                possibleDiscounts);

#if DEBUG
            SetDebugDataOnTransaction(transaction, AllOptimizedForBestDealKey, !possibleDiscounts.Any());
#endif

            // Later
            // Step 4: apply non-overlapped discounts, which may be optimized for speed, i.e. plan b.
            // Step 5: apply overlapped discounts, which again may be optimized for speed, i.e. plan b.
        }

#if DEBUG
        private void WriteDebugInfoSummary(DateTime startDateTime)
        {
            Debug.WriteLine("Starts [{0:MM/dd/yyyy hh:mm:ss.fff}] Ends [{1:MM/dd/yyyy hh:mm:ss.fff}] Paths {2} Steps {3}.", startDateTime, DateTime.UtcNow, this.pathCount, this.stepCount);
        }

        private void WriteDebugInfoForPath(
            DebugLogHeader header,
            decimal newAmount,
            decimal discountValue,
            Stack<AppliedDiscountApplication> appliedDiscountsStack,
            Stack<DiscountApplicationState> discountApplicationStateStack,
            int nextIndex = 0)
        {
            if (header == DebugLogHeader.Path)
            {
                this.pathCount++;
            }
            else
            {
                this.stepCount++;
            }

            if (logDiscountDetails)
            {
                Debug.WriteLine("[{0}] next index {3} got value of {1} with new amount {2} for path: ", header, discountValue, newAmount, nextIndex);

                List<AppliedDiscountApplication> appliedDiscounts = appliedDiscountsStack.ToList();
                appliedDiscounts.Reverse();

                foreach (AppliedDiscountApplication app in appliedDiscounts)
                {
                    Debug.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} deal [{1:0.##}] $ off [{2:0.##}] % off [{3:0.##}] sort [{4}] v [{5:0.##}] on ", app.DiscountApplication.Discount.OfferId, app.DiscountApplication.DealPriceValue, app.DiscountApplication.DiscountAmountValue, app.DiscountApplication.DiscountPercentValue, app.DiscountApplication.SortIndex, app.DiscountApplication.SortValue));

                    foreach (KeyValuePair<int, decimal> pair in app.ItemQuantities)
                    {
                        int itemGroupIndex = pair.Key;
                        decimal quantity = pair.Value;

                        Debug.WriteLine("  " + quantity + "x" + itemGroupIndex + ", ");
                    }

                    Debug.WriteLine(string.Empty);
                }

                Debug.WriteLine("Application state stack: ");

                List<DiscountApplicationState> applicationStates = discountApplicationStateStack.ToList();
                applicationStates.Reverse();

                foreach (DiscountApplicationState applicationState in applicationStates)
                {
                    Debug.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "  App [{0}], # [{1}], v [{2:0.##}], r q: ", applicationState.AppliedDiscountApplication, applicationState.NumberOfTimesApplied, applicationState.Value));
                    for (int x = 0; x < applicationState.RemainingQuantities.Length; x++)
                    {
                        if (applicationState.RemainingQuantities[x] != 0M)
                        {
                            Debug.WriteLine("  " + applicationState.RemainingQuantities[x] + "x" + x + ", ");
                        }
                    }

                    Debug.WriteLine(string.Empty);
                }
            }
        }
#endif
    }
}
