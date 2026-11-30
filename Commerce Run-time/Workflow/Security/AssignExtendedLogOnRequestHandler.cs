/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Workflow
{
    using System;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Services.Messages;
    using Microsoft.Dynamics.Retail.Diagnostics;

    /// <summary>
    /// Encapsulates the workflow required to do assign extended logon.
    /// </summary>
    public sealed class AssignExtendedLogOnRequestHandler : WorkflowRequestHandler<AssignExtendedLogOnRequest, AssignExtendedLogOnResponse>
    {
        /// <summary>
        /// Executes the workflow to create extended logon for user.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        protected override AssignExtendedLogOnResponse Process(AssignExtendedLogOnRequest request)
        {
            ThrowIf.Null(request, "request");

            this.Context.GetCheckAccessRetailOperationAction()(DataModel.RetailOperation.ExtendedLogOn);
            long recordId = -1;

            try
            {
                // Assign extended logon 
                var assignExtendedLogOnServiceRequest = new AssignExtendedLogOnServiceRequest(request.StaffId, request.LogOnType, request.LogOnKey, request.ExtraData);
                var assignExtendedLogOnServiceResponse = this.Context.Execute<AssignExtendedLogOnServiceResponse>(assignExtendedLogOnServiceRequest);

                recordId = assignExtendedLogOnServiceResponse.RecordId;
            }
            catch (Exception ex)
            {
                NetTracer.Error("Assign extended log on failed exception with message {0} and stack trace {1}", ex.Message, ex.StackTrace);
                throw;
            }

            return new AssignExtendedLogOnResponse(recordId);
        }
    }
}