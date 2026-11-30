/*
SAMPLE CODE NOTICE

THIS SAMPLE CODE IS MADE AVAILABLE AS IS.  MICROSOFT MAKES NO WARRANTIES, WHETHER EXPRESS OR IMPLIED, 
OF FITNESS FOR A PARTICULAR PURPOSE, OF ACCURACY OR COMPLETENESS OF RESPONSES, OF RESULTS, OR CONDITIONS OF MERCHANTABILITY.  
THE ENTIRE RISK OF THE USE OR THE RESULTS FROM THE USE OF THIS SAMPLE CODE REMAINS WITH THE USER.  
NO TECHNICAL SUPPORT IS PROVIDED.  YOU MAY NOT DISTRIBUTE THIS CODE UNLESS YOU HAVE A LICENSE AGREEMENT WITH MICROSOFT THAT ALLOWS YOU TO DO SO.
*/

namespace Microsoft.Dynamics.Commerce.Runtime.Workflow
{
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.Dynamics.Commerce.Runtime.Data;
    using Microsoft.Dynamics.Commerce.Runtime.DataModel;
    using Microsoft.Dynamics.Commerce.Runtime.DataServices.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Messages;
    using Microsoft.Dynamics.Commerce.Runtime.Workflow.Composition;

    /// <summary>
    /// Encapsulates the workflow required to get available stores for device.
    /// </summary>
    public sealed class GetAvailableShiftsRequestHandler :
        WorkflowRequestHandler<GetAvailableShiftsRequest, GetAvailableShiftsResponse>
    {
        /// <summary>
        /// Executes the workflow to get available Shifts.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        protected override GetAvailableShiftsResponse Process(GetAvailableShiftsRequest request)
        {
            ThrowIf.Null(request, "request");

            ShiftDataManager shiftManager = new ShiftDataManager(this.Context);

            IEnumerable<Shift> shifts = null;
            EmployeePermissions employeePermission = EmployeePermissionHelper.GetEmployeePermissions(this.Context, this.Context.GetPrincipal().UserId);

            var staffId = this.Context.GetPrincipal().UserId;

            GetCurrentTerminalIdDataRequest dataRequest = new GetCurrentTerminalIdDataRequest();
            string terminalId = this.Context.Execute<SingleEntityDataServiceResponse<string>>(dataRequest).Entity;

            bool isManager = this.Context.GetPrincipal().IsInRole(PipelineRequestHandler.ManagerPrivilegies);
            bool readAllShifts;
            bool includeSharedShifts;

            switch (request.Status)
            {
                case ShiftStatus.Suspended:
                case ShiftStatus.BlindClosed:
                    if (request.Status == ShiftStatus.BlindClosed)
                    {
                        this.Context.GetCheckAccessRetailOperationAction().Invoke(RetailOperation.ShowBlindClosedShifts);
                    }

                    includeSharedShifts = employeePermission.AllowManageSharedShift;
                    readAllShifts = isManager || (includeSharedShifts && employeePermission.AllowMultipleShiftLogOn);

                    // If user is manager or (has permission to logon multiple shifts and allowed to manage shared shifts)
                    // Read all shifts including shared
                    // Else read only shifts that belong to the user and are not shared shifts.
                    if (readAllShifts)
                    {
                        shifts = ShiftDataDataServiceHelper.GetAllStoreShiftsWithStatus(this.Context, this.Context.GetPrincipal().ChannelId, request.Status, request.QueryResultSettings, true);
                    }
                    else
                    {
                        shifts = ShiftDataDataServiceHelper.GetShiftsForStaffWithStatus(this.Context, this.Context.GetPrincipal().ChannelId, staffId, request.Status, includeSharedShifts);
                    }

                    break;
                case ShiftStatus.Open:

                    includeSharedShifts = employeePermission.AllowManageSharedShift || employeePermission.AllowUseSharedShift;
                    readAllShifts = isManager || (includeSharedShifts && employeePermission.AllowMultipleShiftLogOn);

                    // If user is manager or (has permission to logon multiple shifts and allowed to manage or use shared shifts)
                    // Read all terminal shifts including shared
                    // Else read only shifts that belong to the user and are not shared shifts.
                    if (readAllShifts)
                    {
                        var openShiftsOnTerminal = ShiftDataDataServiceHelper.GetAllOpenedShiftsOnTerminal(this.Context, this.Context.GetPrincipal().ChannelId, terminalId, false);
                        var openSharedShiftsOnStore = ShiftDataDataServiceHelper.GetAllOpenedSharedShiftsOnStore(this.Context, this.Context.GetPrincipal().ChannelId);
                        shifts = openShiftsOnTerminal.Union(openSharedShiftsOnStore);
                    }
                    else
                    {
                        IEnumerable<Shift> usableShifts;
                        if (employeePermission.AllowMultipleShiftLogOn)
                    {
                            usableShifts = ShiftDataDataServiceHelper.GetAllOpenedShiftsOnTerminal(this.Context, this.Context.GetPrincipal().ChannelId, terminalId, false);
                    }
                    else
                    {
                            usableShifts = ShiftDataDataServiceHelper.GetOpenedShiftsOnTerminalForStaff(this.Context, this.Context.GetPrincipal().ChannelId, staffId, terminalId, false);
                    }

                        if (includeSharedShifts)
                    {
                            var openSharedShiftsOnStore = ShiftDataDataServiceHelper.GetAllOpenedSharedShiftsOnStore(this.Context, this.Context.GetPrincipal().ChannelId);
                            shifts = usableShifts.Union(openSharedShiftsOnStore);
                    }
                    else
                    {
                            shifts = usableShifts;
                        }
                    }

                    break;
                default:
                    shifts = new Shift[] { };
                    break;
            }

            if (shifts.Count() > 1)
            {
                // shared shifts can appear multiple times on the same register (one for each staff using the shift at a specific terminal)
                // in order to avoid unnecessary duplication for using, resuming, or showing blind closed shifts,
                // shifts are grouped by terminal and shift identifiers, then for each group selects the one matching both current terminal
                // and current staff identifier, if none can be found with this criteria, default to current staff identifier,
                // if still none is found, gets the first one in the group
                shifts = shifts.GroupBy(s => string.Format("{0}.{1}", s.TerminalId, s.ShiftId)).Select(
                    shiftsById =>
                    {
                        var shift = shiftsById.FirstOrDefault(s =>
                            string.Equals(staffId, s.CurrentStaffId) && string.Equals(terminalId, s.CurrentTerminalId));

                        if (shift == null)
                        {
                            shift = shiftsById.FirstOrDefault(s => string.Equals(staffId, s.CurrentStaffId));
                        }

                        return shift != null ? shift : shiftsById.First();
                    });
            }

            return new GetAvailableShiftsResponse(shifts);
        }
    }
}