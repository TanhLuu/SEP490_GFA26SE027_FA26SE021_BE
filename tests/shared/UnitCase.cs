namespace BizConnect.Testing;

/// <summary>Report 5 metadata for one unit test case. The Report 5 generator reads these attributes from source and joins
/// them with the TRX outcome of the decorated test method, so the document always mirrors the executed suite.</summary>
/// <param name="function">Function code from Phan_Tich_Nghiep_Vu.xlsx (sheet Function), e.g. FN-001-01.</param>
/// <param name="id">UTCID within the function, e.g. UTCID01.</param>
/// <param name="type">N (normal), A (abnormal) or B (boundary).</param>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class UnitCaseAttribute(string function, string id, string type) : Attribute
{
    public string Function { get; } = function;
    public string Id { get; } = id;
    public string Type { get; } = type;
    /// <summary>State that must exist before the call (faked data, actor, clock).</summary>
    public string Pre { get; set; } = "";
    /// <summary>Input values passed to the method under test.</summary>
    public string Input { get; set; } = "";
    /// <summary>Expected return value or state.</summary>
    public string Return { get; set; } = "";
    /// <summary>Expected exception (error code) or "None".</summary>
    public string Exception { get; set; } = "None";
    /// <summary>Expected audit/outbox event or "None".</summary>
    public string Log { get; set; } = "None";
}
