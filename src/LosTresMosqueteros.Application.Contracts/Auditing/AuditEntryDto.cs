using System;

namespace LosTresMosqueteros.Auditing;

public class AuditEntryDto
{
    public DateTime ExecutionTime { get; set; }
    public string Operation { get; set; } = string.Empty;
    public AuditResult Result { get; set; }
}
