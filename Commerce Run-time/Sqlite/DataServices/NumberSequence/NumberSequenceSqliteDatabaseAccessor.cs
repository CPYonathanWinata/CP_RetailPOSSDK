/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.DataServices.Sqlite
{
    using Microsoft.Dynamics.Commerce.Runtime.Data;

    /// <summary>
    /// Number sequence sqlite database accessor class.
    /// </summary>
    public class NumberSequenceSqliteDatabaseAccessor : DataStoreAccessor
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="NumberSequenceSqliteDatabaseAccessor"/> class.
        /// </summary>
        /// <param name="context">The request context.</param>
        public NumberSequenceSqliteDatabaseAccessor(RequestContext context)
        {
            this.Context = context;
        }

        /// <summary>
        /// Gets the next sequence value of the number sequence.
        /// </summary>
        /// <param name="sequenceTypeId">The sequence type identifier.</param>
        /// <returns>Returns the number sequence value.</returns>
        public long GetNextNumberSequence(int sequenceTypeId)
        {
            long sequenceNumber;

            using (var context = new SqliteDatabaseContext(this.Context))
            {
                using (IDatabaseTransaction transaction = context.BeginTransaction())
                {
                    if (NumberSequenceQueries.FindNumberSequenceExists(context, sequenceTypeId))
                    {
                        sequenceNumber = NumberSequenceQueries.UpdateSequenceNumber(context, sequenceTypeId);
                    }
                    else
                    {
                        sequenceNumber = NumberSequenceQueries.InsertSequenceNumber(context, sequenceTypeId);
                    }

                    transaction.Commit();
                }
            }

            return sequenceNumber;
        }
    }
}
