namespace BizConnect.Validation;

/// <summary>
/// The structure of an organization's Vietnamese tax ID (mã số thuế): 10 digits whose 10th checks the first nine
/// (weights 31, 29, 23, 19, 17, 13, 7, 5, 3; check = 10 - sum mod 11, so a sum divisible by 11 is never issued), or 13
/// digits for a dependent unit (branch, representative office), written 0123456789-001 with a 001-999 suffix.
/// One definition for every service that accepts a tax ID; each keeps its own error code.
/// </summary>
public static class VietnamTaxId
{
    private static readonly int[] Weights = [31, 29, 23, 19, 17, 13, 7, 5, 3];

    /// <summary>Canonical form: no whitespace; a dependent unit's 13 digits get the dash whether or not it was typed.</summary>
    public static string Normalize(string? value)
    {
        var clean = string.Concat((value ?? "").Where(c => !char.IsWhiteSpace(c)));
        return clean.Length == 13 && clean.All(char.IsAsciiDigit) ? clean[..10] + "-" + clean[10..] : clean;
    }

    /// <summary>Whether a canonical tax ID has the shape of one: 10 digits, or 10 digits, a dash and 3 digits.</summary>
    public static bool HasShape(string taxId) =>
        taxId.Length is 10 or 14 && taxId.AsSpan(0, 10).IndexOfAnyExceptInRange('0', '9') < 0
        && (taxId.Length == 10 || taxId[10] == '-' && taxId.AsSpan(11).IndexOfAnyExceptInRange('0', '9') < 0);

    /// <summary>Whether a canonical tax ID is one the tax authority can issue: its shape, its check digit and, for a
    /// dependent unit, a suffix other than 000.</summary>
    public static bool IsIssuable(string taxId)
    {
        if (!HasShape(taxId) || taxId.EndsWith("-000", StringComparison.Ordinal))
            return false;
        var sum = 0;
        for (var i = 0; i < Weights.Length; i++)
            sum += Weights[i] * (taxId[i] - '0');
        return 10 - sum % 11 == taxId[9] - '0';
    }
}
