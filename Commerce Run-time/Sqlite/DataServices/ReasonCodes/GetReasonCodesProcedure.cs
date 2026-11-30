/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.DataServices.Sqlite.DataServices.ReasonCodes
{
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataServices.Messages;

    /// <summary>
    /// The procedure helper class for getting reason codes.
    /// </summary>
    internal sealed class GetReasonCodesProcedure
    {
        private GetReasonCodesDataRequest request;

        /// <summary>
        /// Initializes a new instance of the <see cref="GetReasonCodesProcedure" /> class.
        /// </summary>
        /// <param name="request">The request message.</param>
        public GetReasonCodesProcedure(GetReasonCodesDataRequest request)
        {
            this.request = request;
        }

        /// <summary>
        /// Executes the procedure.
        /// </summary>
        /// <returns>The collection of reason codes.</returns>
        public ReadOnlyCollection<ReasonCode> Execute()
        {
            const string GetReasonCodesQueryString = @"
            (
	            SELECT 	
		            icv.[INFOCODEID]                AS INFOCODEID,
		            icv.[RECID]                     AS RECID,
		            icv.[ONCEPERTRANSACTION]        AS ONCEPERTRANSACTION,
		            icv.[PRINTPROMPTONRECEIPT]      AS PRINTPROMPTONRECEIPT,
		            icv.[PRINTINPUTONRECEIPT]       AS PRINTINPUTONRECEIPT,
		            icv.[PRINTINPUTNAMEONRECEIPT]   AS PRINTINPUTNAMEONRECEIPT,
		            icv.[INPUTTYPE]                 AS INPUTTYPE,
		            icv.[MINIMUMVALUE]              AS MINIMUMVALUE,
		            icv.[MAXIMUMVALUE]              AS MAXIMUMVALUE,
		            icv.[MINIMUMLENGTH]             AS MINIMUMLENGTH,
		            icv.[MAXIMUMLENGTH]             AS MAXIMUMLENGTH,
		            icv.[INPUTREQUIRED]             AS INPUTREQUIRED,
		            icv.[LINKEDINFOCODEID]          AS LINKEDINFOCODEID,
		            icv.[RANDOMFACTOR]              AS RANDOMFACTOR,
		            icv.[RETAILUSEINFOCODE]         AS RETAILUSEINFOCODE,
		            icv.[PRIORITY]                  AS PRIORITY,
		            COALESCE(rict.[DESCRIPTION], rictd.[DESCRIPTION], icv.[INFOCODEID]) AS DESCRIPTION,
		            COALESCE(rict.[PROMPT], rictd.[PROMPT], icv.[INFOCODEID]) AS PROMPT,
		            COALESCE(rict.[LANGUAGEID], rictd.[LANGUAGEID]) AS LANGUAGEID
	            FROM [crt].[INFOCODEVIEW] icv
	            LEFT JOIN [ax].[RETAILINFOCODETRANSLATION] rict
		            ON icv.[RECID]				= rict.[INFOCODE]
			            AND icv.[DATAAREAID]	= rict.[DATAAREAID]
			            AND rict.[LANGUAGEID]	= @languageId
	            LEFT JOIN [ax].[RETAILINFOCODETRANSLATION] rictd
		            ON icv.[RECID]				= rictd.[INFOCODE]
			            AND icv.[DATAAREAID]	= rictd.[DATAAREAID]
			            AND rictd.[LANGUAGEID]	= @defaultlanguageId
	            WHERE icv.[DATAAREAID] = @DataAreaId 
                        AND (@groupId = '' OR icv.[GROUPID] = @groupId)
            )";

            SqlPagedQuery query = new SqlPagedQuery(this.request.QueryResultSettings)
            {
                From = GetReasonCodesQueryString,
                Aliased = true,
                DatabaseSchema = string.Empty,
                OrderBy = new SortingInfo(ReasonCode.PriorityColumn, false).ToString()
            };

            ReadOnlyCollection<ReasonCode> reasonCodes;

            ReasonCodeDatabaseAccessor reasonCodeAcessor = ReasonCodeDatabaseAccessor.Instantiate(null, this.request.RequestContext);
            reasonCodeAcessor.BuildReasonCodesQuery(this.request.ReasonCodeId, query);

            using (SqliteDatabaseContext context = new SqliteDatabaseContext(this.request.RequestContext))
            {
                reasonCodes = context.ReadEntity<ReasonCode>(query);

                if (reasonCodes.Any())
                {
                    IEnumerable<string> reasonCodeIds = reasonCodes.Select(x => x.ReasonCodeId);

                    QueryResultSettings subCodeSettings = new QueryResultSettings(PagingInfo.NoPagination);
                    GetSubReasonCodesProcedure getSubReasonCodes = new GetSubReasonCodesProcedure(
                        this.request.RequestContext,
                        context,
                        reasonCodeIds,
                        reasonSubCodeId: null,
                        settings: subCodeSettings);

                    ILookup<string, ReasonSubCode> subcodes = getSubReasonCodes.Execute().ToLookup(x => x.ReasonCodeId);

                    foreach (var infoCode in reasonCodes)
                    {
                        infoCode.ReasonSubCodes.Clear();
                        infoCode.ReasonSubCodes.AddRange(subcodes[infoCode.ReasonCodeId]);
                    }
                }
            }

            return reasonCodes;
        }
    }
}
