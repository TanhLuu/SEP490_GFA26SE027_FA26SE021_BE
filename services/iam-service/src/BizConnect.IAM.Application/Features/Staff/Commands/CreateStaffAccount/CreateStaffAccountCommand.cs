using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Staff.Commands.CreateStaffAccount;

public sealed record CreateStaffAccountCommand(CreateStaffAccountRequest Request) : ICommand<StaffAccountResult>;
