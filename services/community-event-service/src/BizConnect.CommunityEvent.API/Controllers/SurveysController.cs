using MediatR;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyTextAnswers;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResponses;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CreateSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.UpdateSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.OpenSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CloseSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CancelSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.SubmitSurveyResponse;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetAvailableSurveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyParticipation;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResults;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}/surveys")]
public sealed class SurveysController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(SurveyDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<SurveyDto>> Create(Guid tenantId, SurveyWriteRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new CreateSurveyCommand(tenantId, request), ct);
        return CreatedAtAction(nameof(Get), new { tenantId, surveyId = result.SurveyId }, result);
    }

    [HttpGet]
    public Task<PageResult<SurveySummary>> List(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20, string? status = null) => sender.Send(new GetSurveysQuery(tenantId, new PageRequest(page, pageSize), status), ct);
    [HttpGet("{surveyId:guid}")]
    public Task<SurveyDto> Get(Guid tenantId, Guid surveyId, CancellationToken ct) => sender.Send(new GetSurveyQuery(tenantId, surveyId), ct);
    [HttpPut("{surveyId:guid}")]
    public Task<SurveyDto> Update(Guid tenantId, Guid surveyId, SurveyWriteRequest request, CancellationToken ct) => sender.Send(new UpdateSurveyCommand(tenantId, surveyId, request), ct);
    [HttpPost("{surveyId:guid}/open")]
    public Task<SurveyDto> Open(Guid tenantId, Guid surveyId, CancellationToken ct) => sender.Send(new OpenSurveyCommand(tenantId, surveyId), ct);
    [HttpPost("{surveyId:guid}/close")]
    public Task<SurveyDto> Close(Guid tenantId, Guid surveyId, CancellationToken ct) => sender.Send(new CloseSurveyCommand(tenantId, surveyId), ct);
    [HttpPost("{surveyId:guid}/cancel")]
    public Task<SurveyDto> Cancel(Guid tenantId, Guid surveyId, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] Application.Common.LifecycleReasonRequest? request, CancellationToken ct) => sender.Send(new CancelSurveyCommand(tenantId, surveyId, request?.Reason), ct);
    [HttpGet("{surveyId:guid}/results")]
    public Task<SurveyResults> Results(Guid tenantId, Guid surveyId, CancellationToken ct) => sender.Send(new GetSurveyResultsQuery(tenantId, surveyId), ct);
    [HttpGet("{surveyId:guid}/questions/{questionId:guid}/text-answers")]
    public Task<PageResult<SurveyTextAnswer>> TextAnswers(Guid tenantId, Guid surveyId, Guid questionId, CancellationToken ct, int page = 1, int pageSize = 20) => sender.Send(new GetSurveyTextAnswersQuery(tenantId, surveyId, questionId, new PageRequest(page, pageSize)), ct);
    [HttpGet("{surveyId:guid}/responses")]
    public Task<PageResult<SurveyResponseDetail>> Responses(Guid tenantId, Guid surveyId, CancellationToken ct, int page = 1, int pageSize = 20) => sender.Send(new GetSurveyResponsesQuery(tenantId, surveyId, new PageRequest(page, pageSize)), ct);
    [HttpGet("available")]
    public Task<PageResult<SurveySummary>> Available(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20, string? view = null) => sender.Send(new GetAvailableSurveysQuery(tenantId, new PageRequest(page, pageSize), view), ct);
    [HttpGet("{surveyId:guid}/participation")]
    public Task<SurveyParticipationDto> Participation(Guid tenantId, Guid surveyId, CancellationToken ct) => sender.Send(new GetSurveyParticipationQuery(tenantId, surveyId), ct);
    [HttpPost("{surveyId:guid}/responses")]
    public Task<SurveySubmissionReceipt> Submit(Guid tenantId, Guid surveyId, SurveySubmitRequest request, CancellationToken ct) => sender.Send(new SubmitSurveyResponseCommand(tenantId, surveyId, request), ct);
}
