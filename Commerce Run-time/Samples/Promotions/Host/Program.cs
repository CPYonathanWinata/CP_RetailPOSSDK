/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Extensions.Promotions.Host
{
    using System;
    using System.Configuration;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using Microsoft.Dynamics.Commerce.Runtime;
    using Microsoft.Dynamics.Commerce.Runtime.Configuration;
    using Microsoft.Dynamics.Commerce.Runtime.Data;

    /// <summary>
    /// Encapsulates the main entry point of the application.
    /// </summary>
    internal sealed class Program
    {
        /// <summary>
        /// The main entry point of the console application.
        /// </summary>
        [SuppressMessage("Microsoft.Globalization", "CA1303:Do not pass literals as localized parameters", MessageId = "System.Console.WriteLine(System.String)", Justification = "Sample project.")]
        [SuppressMessage("Microsoft.Globalization", "CA1303:Do not pass literals as localized parameters", MessageId = "System.Console.WriteLine(System.String,System.Object,System.Object)", Justification = "Sample project.")]
        public static void Main()
        {
            var connectionString = ConfigurationManager.AppSettings["ConnectionString"];
            var section = CommerceRuntimeConfigurationManager.GetConfigurationSection(CommerceRuntimeConfigurationManager.SectionName);
            var configuration = new CommerceRuntimeConfiguration(section, connectionString);

            long channelId = 5637144587;
            var principal = new CommercePrincipal(new CommerceIdentity(channelId, Enumerable.Empty<string>()));

            using (CommerceRuntime runtime = CommerceRuntime.Create(configuration, principal))
            {
                var manager = PromotionsManager.Create(runtime);
                var promotions = manager.GetPromotions();
                foreach (var promotion in promotions)
                {
                    Console.WriteLine("Offer Id: {0};\t Item: {1}", promotion.OfferId, promotion.ItemId);
                }

                var summarizedPromotions = manager.GetSummarizedPromotions();
                foreach (var promotion in summarizedPromotions)
                {
                    Console.WriteLine("Offer Id: {0};\t Item: {1}", promotion.OfferId, promotion.ProductName);
                }
            }

            // show promos until user dismisses console
            Console.WriteLine("Press any key to continue..");
            Console.ReadKey();
        }
    }
}
