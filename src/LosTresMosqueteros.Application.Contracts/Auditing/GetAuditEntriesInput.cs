using System;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace LosTresMosqueteros.Auditing;

public class GetAuditEntriesInput : PagedResultRequestDto
{
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }

    [StringLength(200)]
    public string? Operation { get; set; }

    [EnumDataType(typeof(AuditResult))]
    public AuditResult? Result { get; set; }

}
