using System;
using System.Collections.Generic;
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

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var error in base.Validate(validationContext))
        {
            yield return error;
        }

        if (FromDate > ToDate)
        {
            yield return new ValidationResult(
                "The end date must be on or after the start date.",
                new[] { nameof(FromDate), nameof(ToDate) });
        }
    }
}
