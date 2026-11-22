using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public sealed class BusinessException(int status, string code, int? maxQuestionChars = null) : Exception(code)
{
    public int Status { get; } = status;
    public int? MaxQuestionChars { get; } = maxQuestionChars;
    public string Code { get; } = code;
}
