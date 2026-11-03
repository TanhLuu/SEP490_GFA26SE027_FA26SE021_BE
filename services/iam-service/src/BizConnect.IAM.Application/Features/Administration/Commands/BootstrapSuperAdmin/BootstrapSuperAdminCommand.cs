using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Administration.Commands.BootstrapSuperAdmin;

/// <summary>Operator-only first install: creates the configured Super Admin when none exists.</summary>
public sealed record BootstrapSuperAdminCommand : ICommand<BootstrapSuperAdminResult>;
