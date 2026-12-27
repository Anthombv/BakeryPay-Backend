using BakeryPay.Backend.Persistence;
using BakeryPay.Backend.Services.FingerprintInterchange;
using BakeryPay.Backend.Shared.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BakeryPay.Backend.Controllers;

[ApiController]
[Authorize(Roles = "Administrator")]
[Route("api/fingerprint-interchange")]
public sealed class FingerprintInterchangeController(BakeryPayDbContext database) : ControllerBase
{
    [HttpPost("synthetic")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GenerateSynthetic(CancellationToken cancellationToken)
    {
        try
        {
            var connectionString = database.Database.GetConnectionString()
                ?? throw new InvalidOperationException("Falta la conexión a SQL Server.");
            var (id, recordBytes) = await SyntheticFingerprintExchange.StoreAndReadAsync(connectionString, cancellationToken);
            return Ok(ServiceResult<SyntheticFingerprintExport>.Ok(new(id, recordBytes)));
        }
        catch (SqlException exception) when (exception.Number == 208)
        {
            return Conflict(ServiceResult<SyntheticFingerprintExport>.Fail(
                "La tabla de demostración aún no existe. Ejecuta CreateDemoTable.sql en la base de BakeryPay."));
        }
    }

    public sealed record SyntheticFingerprintExport(Guid Id, byte[] RecordBytes);
}
