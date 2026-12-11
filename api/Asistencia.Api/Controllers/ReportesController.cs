using Asistencia.Application;
using Asistencia.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Asistencia.Api.Controllers;

[ApiController]
[Authorize(Roles = nameof(Rol.Supervisor))]
[Route("api/reportes")]
public sealed class ReportesController(SupervisorService supervisor) : ControllerBase
{
    [HttpGet("asistencia/detalle")]
    [ProducesResponseType<IReadOnlyList<AsistenciaDiaria>>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public async Task<ActionResult<IReadOnlyList<AsistenciaDiaria>>> Detalle(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, CancellationToken ct)
    {
        if (desde is null || hasta is null)
        {
            ModelState.AddModelError("rango", "Indica las fechas desde y hasta.");
            return ValidationProblem();
        }

        try { return Ok(await supervisor.ReporteDiarioAsync(desde.Value, hasta.Value, ct)); }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError("rango", ex.Message);
            return ValidationProblem();
        }
    }

    [HttpGet("asistencia")]
    [ProducesResponseType<IReadOnlyList<ResumenEmpleado>>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public async Task<ActionResult<IReadOnlyList<ResumenEmpleado>>> Asistencia(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, CancellationToken ct)
    {
        if (desde is null || hasta is null)
        {
            ModelState.AddModelError("rango", "Indica las fechas desde y hasta.");
            return ValidationProblem();
        }

        try { return Ok(await supervisor.ReporteAsync(desde.Value, hasta.Value, ct)); }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError("rango", ex.Message);
            return ValidationProblem();
        }
    }
}
