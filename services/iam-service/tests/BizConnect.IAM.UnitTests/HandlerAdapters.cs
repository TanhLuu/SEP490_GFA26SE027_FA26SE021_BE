using System.Net;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Accounts.Commands.ChangePassword;
using BizConnect.IAM.Application.Features.Accounts.Commands.ForgotPassword;
using BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;
using BizConnect.IAM.Application.Features.Accounts.Commands.ResendVerification;
using BizConnect.IAM.Application.Features.Accounts.Commands.ResetPassword;
using BizConnect.IAM.Application.Features.Accounts.Commands.UpdateMyProfile;
using BizConnect.IAM.Application.Features.Accounts.Commands.VerifyEmail;
using BizConnect.IAM.Application.Features.Accounts.Queries.GetMyProfile;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;
using BizConnect.IAM.Application.Features.Administration.Commands.ForceRevokeSessions;
using BizConnect.IAM.Application.Features.Administration.Queries.GetAdminAccount;
using BizConnect.IAM.Application.Features.Administration.Queries.ListAdminAccounts;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authentication.Commands.CompleteInitialPassword;
using BizConnect.IAM.Application.Features.Authentication.Commands.Login;
using BizConnect.IAM.Application.Features.Authentication.Commands.Logout;
using BizConnect.IAM.Application.Features.Authentication.Commands.LogoutAll;
using BizConnect.IAM.Application.Features.Authentication.Commands.RefreshSession;
using BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMyDevice;
using BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMySession;
using BizConnect.IAM.Application.Features.Authentication.Queries.GetMyDevices;
using BizConnect.IAM.Application.Features.Authentication.Queries.GetMySessions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Commands.CreateRole;
using BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;
using BizConnect.IAM.Application.Features.Authorization.Commands.RevokeRoleAssignment;
using BizConnect.IAM.Application.Features.Authorization.Commands.SetRoleActive;
using BizConnect.IAM.Application.Features.Authorization.Commands.UpdateRole;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetEffectivePermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetRole;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetRolePermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.ListPermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.ListRoles;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmMfaEnrollment;
using BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmTotp;
using BizConnect.IAM.Application.Features.Mfa.Commands.DisableTotp;
using BizConnect.IAM.Application.Features.Mfa.Commands.RegenerateRecoveryCodes;
using BizConnect.IAM.Application.Features.Mfa.Commands.ReverifyMfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.SetupMfaEnrollment;
using BizConnect.IAM.Application.Features.Mfa.Commands.SetupTotp;
using BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaLogin;
using BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaRecovery;
using BizConnect.IAM.Application.Features.Mfa.Queries.GetMfaStatus;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Staff.Commands.CreateStaffAccount;
using BizConnect.IAM.Application.Features.Staff.Commands.ReinstateStaff;
using BizConnect.IAM.Application.Features.Staff.Commands.ReissueTemporaryPassword;
using BizConnect.IAM.Application.Features.Staff.Queries.GetStaffAccount;
using BizConnect.IAM.Application.Features.Staff.Queries.ListStaffAccounts;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.UnitTests;

// Each adapter sends a use case to its MediatR handler with the same call shape the test cases were written against,
// so the cases exercise exactly what the controllers, gRPC services and inbox processors send.

public sealed class LifecycleHandlers(IAccountLifecycleStore store, IPasswordHasher passwords, ISecureTokenService tokens,
    IAccountActionMessageSender sender, PasswordPolicy policy, AccountActionTokenOptions options, TimeProvider time)
{
    public AccountActions Actions { get; } = new(store, passwords, tokens, sender, options, time);
    public Task<RegisteredAccount> RegisterAsync(RegisterRequest request, CancellationToken ct = default) =>
        new RegisterAccountCommandHandler(store, passwords, tokens, policy, Actions, time).Handle(new(request), ct);
    public Task VerifyEmailAsync(string rawToken, CancellationToken ct = default) =>
        new VerifyEmailCommandHandler(store, tokens, Actions, time).Handle(new(new VerifyEmailRequest { Token = rawToken }), ct);
    public Task ResendVerificationAsync(string email, CancellationToken ct = default) =>
        new ResendVerificationCommandHandler(Actions).Handle(new(new EmailRequest { Email = email }), ct);
    public Task ForgotPasswordAsync(string email, CancellationToken ct = default) =>
        new ForgotPasswordCommandHandler(Actions).Handle(new(new EmailRequest { Email = email }), ct);
    public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default) =>
        new ResetPasswordCommandHandler(store, tokens, policy, Actions, time).Handle(new(request), ct);
    public Task ChangePasswordAsync(Guid accountId, ChangePasswordRequest request, CancellationToken ct = default) =>
        new ChangePasswordCommandHandler(store, passwords, policy, Actions, time).Handle(new(accountId, request), ct);
    public Task<AccountProfile> GetMyProfileAsync(Guid accountId, CancellationToken ct = default) =>
        new GetMyProfileQueryHandler(store, Actions).Handle(new(accountId), ct);
    public Task<AccountProfile> UpdateMyProfileAsync(Guid accountId, UpdateProfileRequest request, CancellationToken ct = default) =>
        new UpdateMyProfileCommandHandler(store, Actions, time).Handle(new(accountId, request), ct);
}

public sealed class AuthenticationHandlers(IAccountLifecycleStore accounts, IAuthenticationStore store,
    IPasswordHasher passwords, IDummyPasswordVerifier dummy, ISecureTokenService tokens,
    SessionTokenIssuer issuer, LoginSecurityPolicy security, SessionOptions sessions,
    IMfaRequirementEvaluator mfa, IMfaChallengeTokens challenges, TotpOptions totp,
    PasswordPolicyOptions passwordOptions, TimeProvider clock)
{
    private readonly SessionActions _sessions = new(accounts, store, clock);
    public Task<LoginResult> LoginAsync(LoginRequest request, IPAddress? ip, CancellationToken ct = default) =>
        new LoginCommandHandler(accounts, store, passwords, dummy, tokens, issuer, _sessions, security, sessions, mfa, challenges, totp,
            passwordOptions, clock).Handle(new(request, ip), ct);
    public Task<TokenPair> RefreshAsync(string raw, CancellationToken ct = default) =>
        new RefreshSessionCommandHandler(accounts, store, tokens, issuer, _sessions, sessions, clock)
            .Handle(new(new RefreshRequest { RefreshToken = raw }), ct);
    public Task<IReadOnlyList<SessionView>> SessionsAsync(Guid accountId, Guid currentSession, CancellationToken ct = default, int page = 1, int pageSize = 20) =>
        new GetMySessionsQueryHandler(store).Handle(new(accountId, currentSession, page, pageSize), ct);
    public Task<IReadOnlyList<DeviceView>> DevicesAsync(Guid accountId, CancellationToken ct = default, int page = 1, int pageSize = 20) =>
        new GetMyDevicesQueryHandler(store).Handle(new(accountId, page, pageSize), ct);
    public Task LogoutAsync(Guid accountId, Guid sessionId, CancellationToken ct = default) =>
        new LogoutCommandHandler(_sessions).Handle(new(accountId, sessionId), ct);
    public Task LogoutAllAsync(Guid accountId, CancellationToken ct = default) =>
        new LogoutAllCommandHandler(_sessions).Handle(new(accountId), ct);
    public Task RevokeSessionAsync(Guid accountId, Guid sessionId, CancellationToken ct = default) =>
        new RevokeMySessionCommandHandler(_sessions).Handle(new(accountId, sessionId), ct);
    public Task RevokeDeviceAsync(Guid accountId, Guid deviceId, CancellationToken ct = default) =>
        new RevokeMyDeviceCommandHandler(_sessions).Handle(new(accountId, deviceId), ct);
}

public sealed class InitialPasswordHandlers(IAccountLifecycleStore accounts, IAuthenticationStore authentication,
    IMfaChallengeTokens challenges, IPasswordHasher passwords, PasswordPolicy policy, LifecycleHandlers lifecycle, TimeProvider clock)
{
    public Task CompleteAsync(InitialPasswordRequest request, CancellationToken ct = default) =>
        new CompleteInitialPasswordCommandHandler(accounts, authentication, challenges, passwords, policy, lifecycle.Actions, clock)
            .Handle(new(request), ct);
}

public sealed class MfaHandlers(IAccountLifecycleStore accounts, IAuthenticationStore authentication, IMfaStore store,
    IMfaRequirementEvaluator requirements, IMfaSecretProtector protector, ITotpService totp, IRecoveryCodeService recovery,
    IMfaChallengeTokens challenges, SessionTokenIssuer issuer, IPasswordHasher passwords, PasswordPolicyOptions passwordOptions,
    TotpOptions options, SessionOptions sessionOptions, TimeProvider clock)
{
    private readonly MfaActions _mfa = new(accounts, authentication, store, requirements, protector, totp, recovery, challenges, issuer,
        passwords, passwordOptions, options, sessionOptions, clock);
    public Task<MfaStatus> StatusAsync(Guid account, Guid session, CancellationToken ct = default) =>
        new GetMfaStatusQueryHandler(_mfa, store, requirements).Handle(new(account, session), ct);
    public Task<MfaSetupResult> SetupAsync(Guid account, Guid session, string password, bool reset = false, CancellationToken ct = default) =>
        new SetupTotpCommandHandler(_mfa, store).Handle(new(account, session, new MfaPasswordRequest { CurrentPassword = password }, reset), ct);
    public Task<MfaRecoveryResult> ConfirmAsync(Guid account, Guid session, Guid factorId, string code, bool reset = false, CancellationToken ct = default) =>
        new ConfirmTotpCommandHandler(_mfa, store, accounts).Handle(new(account, session, new MfaConfirmRequest { FactorId = factorId, Code = code }, reset), ct);
    public Task<TokenPair> VerifyLoginAsync(string token, string code, bool useRecovery = false, CancellationToken ct = default) => useRecovery
        ? new VerifyMfaRecoveryCommandHandler(_mfa).Handle(new(new MfaRecoveryRequest { ChallengeToken = token, RecoveryCode = code }), ct)
        : new VerifyMfaLoginCommandHandler(_mfa).Handle(new(new MfaChallengeRequest { ChallengeToken = token, Code = code }), ct);
    public Task<MfaSetupResult> EnrollmentSetupAsync(string token, CancellationToken ct = default) =>
        new SetupMfaEnrollmentCommandHandler(_mfa, challenges).Handle(new(new MfaEnrollRequest { ChallengeToken = token }), ct);
    public Task<MfaEnrollmentResult> EnrollmentConfirmAsync(string token, Guid factorId, string code, CancellationToken ct = default) =>
        new ConfirmMfaEnrollmentCommandHandler(_mfa, store, challenges)
            .Handle(new(new MfaEnrollConfirmRequest { ChallengeToken = token, FactorId = factorId, Code = code }), ct);
    public Task ReverifyAsync(Guid account, Guid session, string code, CancellationToken ct = default) =>
        new ReverifyMfaCommandHandler(_mfa, store).Handle(new(account, session, new MfaCodeRequest { Code = code }), ct);
    public Task<MfaRecoveryResult> RegenerateAsync(Guid account, Guid session, string password, CancellationToken ct = default) =>
        new RegenerateRecoveryCodesCommandHandler(_mfa, store).Handle(new(account, session, new MfaPasswordRequest { CurrentPassword = password }), ct);
    public Task DisableAsync(Guid account, Guid session, string password, CancellationToken ct = default) =>
        new DisableTotpCommandHandler(_mfa, store, requirements, accounts).Handle(new(account, session, new MfaPasswordRequest { CurrentPassword = password }), ct);
}

public sealed class AdministrationHandlers(IAuthorizationStore transactions, IAccountAdministrationStore store,
    IAccountLifecycleStore accounts, IScopedAuthorizationService authorization, ILastSuperAdminGuard lastAdmin,
    ICurrentAccount current, TimeProvider clock)
{
    private readonly AdminAccountActions _admin = new(accounts, authorization, current);
    public Task<Page<AdminAccountView>> ListAsync(string? search = null, AccountStatus? status = null, AccountCreationSource? source = null,
        bool? verified = null, int page = 1, int size = 20, CancellationToken ct = default) =>
        new ListAdminAccountsQueryHandler(store, _admin, clock).Handle(new(search, status, source, verified, page, size), ct);
    public Task<AdminAccountDetail> GetAsync(Guid id, CancellationToken ct = default) =>
        new GetAdminAccountQueryHandler(store, _admin, clock).Handle(new(id), ct);
    public Task<AdminAccountView> ChangeStateAsync(Guid id, string action, AdminActionRequest request, CancellationToken ct = default) =>
        new ChangeAccountStateCommandHandler(transactions, store, accounts, lastAdmin, _admin, clock).Handle(new(id, action, request), ct);
    public Task<ForceRevokeResult> ForceRevokeAsync(Guid id, AdminActionRequest request, CancellationToken ct = default) =>
        new ForceRevokeSessionsCommandHandler(transactions, store, accounts, _admin, clock).Handle(new(id, request), ct);
}

public sealed class RoleHandlers(IAuthorizationStore store, IAccountLifecycleStore accounts,
    IScopedAuthorizationService authorization, ICurrentAccount current, ScopeRules rules, TimeProvider clock)
{
    private readonly RoleActions _roles = new(store, accounts, authorization, current, rules, clock);
    public Task<RoleView> CreateAsync(CreateRoleRequest request, CancellationToken ct = default) =>
        new CreateRoleCommandHandler(store, _roles, clock).Handle(new(request), ct);
    public Task<Page<RoleView>> ListAsync(OwnerScopeType type, Guid? id, int page = 1, int size = 20, CancellationToken ct = default) =>
        new ListRolesQueryHandler(store, _roles).Handle(new(type, id, page, size), ct);
    public Task<RoleView> GetAsync(Guid id, CancellationToken ct = default) => new GetRoleQueryHandler(_roles).Handle(new(id), ct);
    public Task<IReadOnlyList<PermissionView>> GetRolePermissionsAsync(Guid id, CancellationToken ct = default) =>
        new GetRolePermissionsQueryHandler(store, _roles).Handle(new(id), ct);
    public Task<RoleView> UpdateAsync(Guid id, UpdateRoleRequest request, CancellationToken ct = default) =>
        new UpdateRoleCommandHandler(store, _roles, clock).Handle(new(id, request), ct);
    public Task<RoleView> SetActiveAsync(Guid id, VersionRequest request, bool active, CancellationToken ct = default) =>
        new SetRoleActiveCommandHandler(store, _roles, clock).Handle(new(id, request, active), ct);
    public Task<RoleView> ReplacePermissionsAsync(Guid id, RolePermissionsRequest request, CancellationToken ct = default) =>
        new ReplaceRolePermissionsCommandHandler(store, _roles, clock).Handle(new(id, request), ct);
    public Task<IReadOnlyList<PermissionView>> PermissionsAsync(Scope scope, CancellationToken ct = default) =>
        new ListPermissionsQueryHandler(store, _roles).Handle(new(scope.Type, scope.Id), ct);
    public Task<EffectivePermissions> EffectiveAsync(Scope scope, CancellationToken ct = default) =>
        new GetEffectivePermissionsQueryHandler(authorization, current, _roles).Handle(new(scope.Type, scope.Id), ct);
    public Task<AssignmentView> RevokeAsync(Guid id, RevokeRoleRequest request, CancellationToken ct = default) =>
        new RevokeRoleAssignmentCommandHandler(store, _roles, rules, clock).Handle(new(id, request), ct);
}

public sealed class StaffHandlers(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    StaffDelegationValidator delegation, IScopedAuthorizationService authorization, ICurrentAccount current, IStaffWelcomeMessageSender sender,
    IPasswordHasher passwords, PasswordPolicy policy, TimeProvider clock)
{
    private readonly StaffActions _staff = new(accounts, authorization, current, sender);
    public Task<StaffAccountResult> CreateAsync(CreateStaffAccountRequest request, CancellationToken ct = default) =>
        new CreateStaffAccountCommandHandler(transactions, accounts, delegation, _staff, passwords, policy, clock).Handle(new(request), ct);
    public Task<StaffAccountResult> ReissueTemporaryPasswordAsync(Guid accountId, StaffScopeRequest request, CancellationToken ct = default) =>
        new ReissueTemporaryPasswordCommandHandler(transactions, accounts, delegation, _staff, passwords, policy, clock).Handle(new(accountId, request), ct);
    public Task<Page<AssignmentView>> ListAsync(StaffScopeRequest request, RoleAssignmentStatus? status, int page, int size, CancellationToken ct = default) =>
        new ListStaffAccountsQueryHandler(transactions, _staff).Handle(new(request, status, page, size), ct);
    public Task<AssignmentView> ReinstateAsync(Guid accountId, ReinstateStaffRequest request, CancellationToken ct = default) =>
        new ReinstateStaffCommandHandler(transactions, accounts, delegation, _staff, clock).Handle(new(accountId, request), ct);
    public Task<StaffAccountDetail> DetailAsync(Guid accountId, StaffScopeRequest request, CancellationToken ct = default) =>
        new GetStaffAccountQueryHandler(transactions, accounts, _staff).Handle(new(accountId, request), ct);
}
