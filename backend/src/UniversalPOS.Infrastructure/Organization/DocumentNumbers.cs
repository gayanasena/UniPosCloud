using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Localization;
using UniversalPOS.Domain.Sales;
using UniversalPOS.Infrastructure.Persistence;

namespace UniversalPOS.Infrastructure.Organization;

internal static class DocumentNumbers
{
    public static async Task<string> NextAsync(
        AppDbContext db,
        Guid tenantId,
        Guid branchId,
        string branchCode,
        string documentType,
        string timeZone,
        CancellationToken cancellationToken)
    {
        var localNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZones.Resolve(timeZone));
        var year = localNow.Year;
        var sequence = await db.DocumentSequences.FirstOrDefaultAsync(
            row => row.BranchId == branchId && row.DocumentType == documentType && row.Year == year,
            cancellationToken);

        if (sequence is null)
        {
            sequence = new DocumentSequence
            {
                TenantId = tenantId,
                BranchId = branchId,
                DocumentType = documentType,
                Year = year,
                NextNumber = 1
            };
            db.DocumentSequences.Add(sequence);
        }

        var number = sequence.NextNumber;
        sequence.NextNumber++;
        sequence.Version++;
        return $"{documentType}-{branchCode}-{year}-{number:000000}";
    }
}

internal static class BusinessClock
{
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc, DateOnly From, DateOnly To) Range(
        string timeZone,
        DateOnly? from,
        DateOnly? to)
    {
        var zone = TimeZones.Resolve(timeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var startDate = from ?? today;
        var endDate = to ?? today;
        if (endDate < startDate)
            throw new Application.Common.AppException("INVALID_RANGE", "The end date is before the start date.");

        var startUtc = TimeZoneInfo.ConvertTimeToUtc(startDate.ToDateTime(TimeOnly.MinValue), zone);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(endDate.AddDays(1).ToDateTime(TimeOnly.MinValue), zone);
        return (startUtc, endUtc, startDate, endDate);
    }
}
