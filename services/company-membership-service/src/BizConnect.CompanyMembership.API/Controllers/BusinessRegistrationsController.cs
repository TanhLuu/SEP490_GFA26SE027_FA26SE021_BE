using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/business-registrations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BusinessRegistrationsController(RegistrationService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<RegistrationView>> Create(RegistrationInput input, CancellationToken ct)
    { var view = await service.CreateAsync(input, ct); return CreatedAtAction(nameof(Get), new { registrationId = view.Registration.RegistrationId }, view); }
    [HttpGet("{registrationId:guid}")] public Task<RegistrationView> Get(Guid registrationId, CancellationToken ct) => service.GetAsync(registrationId, false, ct);
    [HttpPut("{registrationId:guid}")] public Task<RegistrationView> Edit(Guid registrationId, RegistrationInput input, CancellationToken ct) => service.EditAsync(registrationId, input, ct);
    [HttpPost("{registrationId:guid}/submit")] public Task<RegistrationView> Submit(Guid registrationId, VersionCommand input, CancellationToken ct)
        => service.TransitionAsync(registrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = input.Version }, false, false, ct);
    [HttpPost("{registrationId:guid}/resubmit")] public Task<RegistrationView> Resubmit(Guid registrationId, VersionCommand input, CancellationToken ct)
        => service.TransitionAsync(registrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = input.Version }, false, true, ct);
    [HttpGet("{registrationId:guid}/history")] public Task<IReadOnlyList<BusinessRegistrationHistory>> History(Guid registrationId, CancellationToken ct) => service.HistoryAsync(registrationId, false, ct);
    [HttpGet("{registrationId:guid}/documents")] public Task<IReadOnlyList<BusinessRegistrationDocument>> Documents(Guid registrationId, CancellationToken ct) => service.DocumentsAsync(registrationId, false, ct);
    [HttpPost("{registrationId:guid}/documents")] public async Task<ActionResult<BusinessRegistrationDocument>> Document(Guid registrationId, DocumentInput input, CancellationToken ct)
    { var document = await service.AddDocumentAsync(registrationId, input, ct); return CreatedAtAction(nameof(Documents), new { registrationId }, document); }
}
[ApiController, Authorize, Route("api/admin/business-registrations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminBusinessRegistrationsController(RegistrationService service) : ControllerBase
{
    [HttpGet] public Task<RegistrationPage> List(CancellationToken ct, [FromQuery] BusinessRegistrationStatus? status = null, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => service.ListAsync(status, search, page, pageSize, ct);
    [HttpGet("{registrationId:guid}")] public Task<RegistrationView> Get(Guid registrationId, CancellationToken ct) => service.GetAsync(registrationId, true, ct);
    [HttpGet("{registrationId:guid}/history")] public Task<IReadOnlyList<BusinessRegistrationHistory>> History(Guid registrationId, CancellationToken ct) => service.HistoryAsync(registrationId, true, ct);
    [HttpGet("{registrationId:guid}/documents")] public Task<IReadOnlyList<BusinessRegistrationDocument>> Documents(Guid registrationId, CancellationToken ct) => service.DocumentsAsync(registrationId, true, ct);
    [HttpPost("{registrationId:guid}/start-review")] public Task<RegistrationView> Review(Guid registrationId, ReviewCommand input, CancellationToken ct)
        => service.TransitionAsync(registrationId, BusinessRegistrationStatus.UNDER_REVIEW, input, true, false, ct);
    [HttpPost("{registrationId:guid}/request-more-info")] public Task<RegistrationView> MoreInfo(Guid registrationId, ReviewCommand input, CancellationToken ct)
        => service.TransitionAsync(registrationId, BusinessRegistrationStatus.NEED_MORE_INFO, input, true, false, ct);
    [HttpPost("{registrationId:guid}/approve")] public Task<RegistrationView> Approve(Guid registrationId, ReviewCommand input, CancellationToken ct)
        => service.TransitionAsync(registrationId, BusinessRegistrationStatus.APPROVED, input, true, false, ct);
    [HttpPost("{registrationId:guid}/reject")] public Task<RegistrationView> Reject(Guid registrationId, ReviewCommand input, CancellationToken ct)
        => service.TransitionAsync(registrationId, BusinessRegistrationStatus.REJECTED, input, true, false, ct);
}
