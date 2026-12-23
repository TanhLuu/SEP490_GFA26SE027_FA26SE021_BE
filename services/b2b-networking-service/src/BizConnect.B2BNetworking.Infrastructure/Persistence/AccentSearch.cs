using BizConnect.B2BNetworking.Application.Features.Matching;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

/// <summary>Text search ignores letter case and Vietnamese marks: "gao" finds "Gạo". Compare
/// <see cref="Term"/> with <c>B2BNetworkingDbContext.Translate(column, Accents, Plain).ToLower()</c>.</summary>
internal static class AccentSearch
{
    // Combining marks at the end have no counterpart, so they are removed.
    internal const string Accents = "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬÈÉẺẼẸÊỀẾỂỄỆÌÍỈĨỊÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢÙÚỦŨỤƯỪỨỬỮỰỲÝỶỸỴĐ\u0300\u0301\u0303\u0309\u0323\u0302\u0306\u031B";
    internal const string Plain = "aaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyydaaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyyd";

    internal static string Term(string keyword) => BasicMatching.Fold(keyword.Trim());
}
