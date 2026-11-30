/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.DataServices.Sqlite
{
    using System;
    using Microsoft.Dynamics.Commerce.Runtime.Data;

    internal static class NumberSequenceQueries
    {
        /// <summary>
        /// Find whether the number sequence exists.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="sequenceTypeId">The sequence type identifier.</param>
        /// <returns>Returns boolean flag whether the number sequence exists.</returns>
        public static bool FindNumberSequenceExists(SqliteDatabaseContext context, int sequenceTypeId)
        {
            const string NumberSequenceQuery = @"SELECT COUNT(*)
                                            FROM [ax].RETAILPOSSEEDDATA
                                            WHERE DATATYPE = @i_TypeId AND STORENUMBER = @nvc_StoreId AND TERMINALID = @nvc_TerminalId AND DATAAREAID = @nvc_DataAreaId";

            var result = ExecuteNumberSequenceGetQuery(context, sequenceTypeId, NumberSequenceQuery);

            return result > 0;
        }

        /// <summary>
        /// Inserts the sequence number.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="sequenceTypeId">The sequence type identifier.</param>
        /// <returns>Returns the number sequence value.</returns>
        public static long InsertSequenceNumber(SqliteDatabaseContext context, int sequenceTypeId)
        {
            const long SequenceNumber = 1;
            const string NumberSequenceQuery = @"INSERT INTO [ax].RETAILPOSSEEDDATA 
                                                        (DATATYPE, STORENUMBER, TERMINALID, DATAAREAID, DATAVALUE)
                                                 VALUES
                                                        (@i_TypeId, @nvc_StoreId, @nvc_TerminalId, @nvc_DataAreaId, @i_NextAvailableSequenceId);";

            var sqlQuery = new SqlQuery(NumberSequenceQuery);

            sqlQuery.Parameters["@i_TypeId"] = sequenceTypeId;
            sqlQuery.Parameters["@i_NextAvailableSequenceId"] = SequenceNumber + 1;
            sqlQuery.Parameters["@nvc_StoreId"] = context.StoreNumber;
            sqlQuery.Parameters["@nvc_DataAreaId"] = context.ChannelId;
            sqlQuery.Parameters["@nvc_TerminalId"] = context.TerminalId;

            context.ExecuteNonQuery(sqlQuery);

            return SequenceNumber;
        }

        /// <summary>
        /// Updates the sequence number.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="sequenceTypeId">The sequence type identifier.</param>
        /// <returns>Returns the number sequence value.</returns>
        public static long UpdateSequenceNumber(SqliteDatabaseContext context, int sequenceTypeId)
        {
            long nextAvailable = GetNumberSequenceValue(context, sequenceTypeId);

            long sequenceNumber = nextAvailable + 1;

            const string NumberSequenceQuery = @"UPDATE [ax].RETAILPOSSEEDDATA
                                                SET
                                                    DATAVALUE = @i_NextAvailableSequenceId
                                                WHERE
                                                    DATATYPE = @i_TypeId AND
                                                    STORENUMBER = @nvc_StoreId AND
                                                    TERMINALID = @nvc_TerminalId AND
                                                    DATAAREAID = @nvc_DataAreaId;";

            var sqlQuery = new SqlQuery(NumberSequenceQuery);

            sqlQuery.Parameters["@i_TypeId"] = sequenceTypeId;
            sqlQuery.Parameters["@i_NextAvailableSequenceId"] = sequenceNumber;
            sqlQuery.Parameters["@nvc_StoreId"] = context.StoreNumber;
            sqlQuery.Parameters["@nvc_DataAreaId"] = context.ChannelId;
            sqlQuery.Parameters["@nvc_TerminalId"] = context.TerminalId;

            context.ExecuteNonQuery(sqlQuery);

            return nextAvailable;
        }

        private static long GetNumberSequenceValue(SqliteDatabaseContext context, int sequenceTypeId)
        {
            const string NumberSequenceQuery = @"SELECT DATAVALUE
                                            FROM [ax].RETAILPOSSEEDDATA
                                            WHERE DATATYPE = @i_TypeId AND STORENUMBER = @nvc_StoreId AND TERMINALID = @nvc_TerminalId AND DATAAREAID = @nvc_DataAreaId";

            return ExecuteNumberSequenceGetQuery(context, sequenceTypeId, NumberSequenceQuery);
        }

        private static long ExecuteNumberSequenceGetQuery(SqliteDatabaseContext context, int sequenceTypeId, string numberSequenceQuery)
        {
            var sqlQuery = new SqlQuery(numberSequenceQuery);

            sqlQuery.Parameters["@i_TypeId"] = sequenceTypeId;
            sqlQuery.Parameters["@nvc_DataAreaId"] = context.ChannelId;
            sqlQuery.Parameters["@nvc_StoreId"] = context.StoreNumber;
            sqlQuery.Parameters["@nvc_TerminalId"] = context.TerminalId;

            return (long)context.ExecuteScalar(sqlQuery, typeof(long));
        }
    }
}
