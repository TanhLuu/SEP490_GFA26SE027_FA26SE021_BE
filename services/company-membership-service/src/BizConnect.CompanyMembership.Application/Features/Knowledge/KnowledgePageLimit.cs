namespace BizConnect.CompanyMembership.Application.Features.Knowledge;

/// <summary>Longest association document AI accepts; a page is counted as this many characters.</summary>
public sealed record KnowledgePageLimit(int MaxPages, int CharactersPerPage);
