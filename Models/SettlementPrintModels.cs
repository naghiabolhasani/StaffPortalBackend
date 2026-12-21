using System.Collections.Generic;

namespace StaffPortal.Models;

public sealed class SettlementPrintRequest
{
    public long ContractRef { get; set; }
}

public sealed class SettlementPrintData
{
    public Dictionary<string, object?> Values { get; set; } = new();
    public IEnumerable<dynamic> Payments { get; set; } = new List<dynamic>();
    public IEnumerable<dynamic> Wages { get; set; } = new List<dynamic>();
}
