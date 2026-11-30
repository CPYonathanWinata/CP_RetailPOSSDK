/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Extensions.Promotions.Service
{
    using System.Runtime.Serialization;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;

    /// <summary>
    /// Get the request to retrieve all the promotions for a {Channel, Catalog} pair.
    /// </summary>
    [DataContract]
    public sealed class GetPromotionsServiceRequest : Request
    {
        /// <summary>
        /// Gets or sets the channel identifier.
        /// </summary>
        [DataMember]
        public long ChannelId { get; set; }

        /// <summary>
        /// Gets or sets the catalog identifier.
        /// </summary>
        [DataMember]
        public long CatalogId { get; set; }

        /// <summary>
        /// Gets or sets the promotion type.
        /// </summary>
        [DataMember]
        public PeriodicDiscountOfferType PromotionType { get; set; }
    }
}