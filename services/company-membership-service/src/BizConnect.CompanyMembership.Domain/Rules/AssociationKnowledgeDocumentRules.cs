using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class AssociationKnowledgeDocumentRules
{
    public static bool HasOriginalFile(this AssociationKnowledgeDocument document) => document.OriginalFileContent is not null;
}
