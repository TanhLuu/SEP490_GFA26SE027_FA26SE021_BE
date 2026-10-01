using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class AssociationRegistrationInformationRequest
{
    private AssociationRegistrationInformationRequest()
    {
    }

    internal AssociationRegistrationInformationRequest(
        Guid associationRegistrationId,
        Guid requestedByAccountId,
        string? requestMessage,
        DateTimeOffset requestedAt)
    {
        Guard.NotEmpty(associationRegistrationId, nameof(AssociationRegistrationId));
        Guard.NotEmpty(requestedByAccountId, nameof(RequestedByAccountId));
        InformationRequestId = Guid.NewGuid();
        AssociationRegistrationId = associationRegistrationId;
        RequestedByAccountId = requestedByAccountId;
        RequestMessage = Guard.Required(requestMessage, nameof(RequestMessage));
        Status = InformationRequestStatus.OPEN;
        RequestedAt = requestedAt.ToUniversalTime();
    }

    public Guid InformationRequestId { get; private set; }

    public Guid AssociationRegistrationId { get; private set; }

    public Guid RequestedByAccountId { get; private set; }

    public string RequestMessage { get; private set; } = string.Empty;

    public InformationRequestStatus Status { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset? RespondedAt { get; private set; }

    public string? ResponseMessage { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public AssociationRegistration Registration { get; private set; } = null!;

    internal void Respond(string? responseMessage, DateTimeOffset respondedAt)
    {
        if (Status != InformationRequestStatus.OPEN)
        {
            throw new DomainValidationException("Only an OPEN information request can be responded to.");
        }

        ResponseMessage = Guard.Required(responseMessage, nameof(ResponseMessage));
        RespondedAt = respondedAt.ToUniversalTime();
        Status = InformationRequestStatus.RESPONDED;
    }
}
