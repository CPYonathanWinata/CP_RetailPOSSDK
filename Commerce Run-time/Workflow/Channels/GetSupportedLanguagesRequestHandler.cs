/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Workflow
{
    using System.Collections.ObjectModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataServices.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;

    /// <summary>
    /// Encapsulates the workflow required to retrieve supported languages.
    /// </summary>
    public class GetSupportedLanguagesRequestHandler : WorkflowRequestHandler<GetSupportedLanguagesRequest, GetSupportedLanguagesResponse>
    {
        /// <summary>
        /// Executes the workflow associated with retrieving list of supported languages.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        protected override GetSupportedLanguagesResponse Process(GetSupportedLanguagesRequest request)
        {
            ThrowIf.Null(request, "request");

            GetSupportedLanguagesDataRequest getSupportedLanguagesDataRequest = new GetSupportedLanguagesDataRequest(request.QueryResultSettings);
            ReadOnlyCollection<SupportedLanguage> languages = this.Context.Execute<EntityDataServiceResponse<SupportedLanguage>>(getSupportedLanguagesDataRequest).EntityCollection;

            var response = new GetSupportedLanguagesResponse(languages);

            return response;
        }
    }
}
