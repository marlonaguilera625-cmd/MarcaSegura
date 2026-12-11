using Asistencia.Application;
using Asistencia.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Asistencia.Api.Controllers;

[ApiController]
[Route("api/marcaciones")]
public sealed class MarcacionesController(HistorialService historial, MarcacionService marcaciones, SupervisorService supervisor) : ControllerBase
{
    [Authorize(Roles = nameof(Rol.Supervisor))]
    [HttpGet]
    [ProducesResponseType<PaginaEquipo>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public async Task<ActionResult<PaginaEquipo>> Equipo([FromQuery] ConsultaEquipo consulta, CancellationToken ct)
    {
        try { return Ok(await supervisor.EquipoAsync(consulta, ct)); }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError("filtros", ex.Message);
            return ValidationProblem();
        }
    }

    [Authorize(Roles = nameof(Rol.Empleado))]
    [HttpPost]
    [ProducesResponseType<MarcacionDetalle>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<MarcacionDetalle>> Crear(CrearMarcacionRequest request, CancellationToken ct)
    {
        if (!User.TryGetUsuarioId(out var empleadoId))
            return Unauthorized();

        try
        {
            var (estado, marca) = await marcaciones.CrearAsync(empleadoId, request, ct);
            if (marca is not null)
                return CreatedAtAction(nameof(Obtener), new { id = marca.Id }, marca);

            if (estado == RegistroMarcacion.SitioNoDisponible)
                return Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "El sitio ya no está disponible para registrar esta marcación.",
                    extensions: new Dictionary<string, object?> { ["codigo"] = "sitio_no_disponible" });

            if (estado == RegistroMarcacion.SitioInactivo)
                return Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "El sitio está inactivo. La marcación no fue aceptada.",
                    extensions: new Dictionary<string, object?> { ["codigo"] = "sitio_inactivo" });

            return Problem(statusCode: StatusCodes.Status409Conflict, title: estado == RegistroMarcacion.Duplicada
                ? "Ya existe una marcación con ese identificador."
                : "Las entradas y salidas deben alternarse dentro de la jornada.");
        }
        catch (FotoDemasiadoGrandeException)
        {
            return Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "La selfie supera los 500 KB.");
        }
        catch (ArgumentException exception)
        {
            ModelState.AddModelError("marcacion", exception.Message);
            return ValidationProblem();
        }
    }

    [Authorize(Roles = nameof(Rol.Empleado) + "," + nameof(Rol.Supervisor))]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<MarcacionDetalle>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MarcacionDetalle>> Obtener(Guid id, CancellationToken ct)
    {
        if (!User.TryGetUsuarioId(out var usuarioId))
            return Unauthorized();

        var marca = await marcaciones.ObtenerAsync(id, User.IsInRole(nameof(Rol.Supervisor)) ? null : usuarioId, ct);
        return marca is null ? NotFound() : Ok(marca);
    }

    [Authorize(Roles = nameof(Rol.Empleado))]
    [HttpGet("mias")]
    [ProducesResponseType<IReadOnlyList<HistorialDia>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<HistorialDia>>> Mias(
        [FromQuery] string? desde, [FromQuery] string? hasta, CancellationToken ct)
    {
        if (!User.TryGetUsuarioId(out var id))
            return Unauthorized();

        RangoHistorial rango;
        try
        {
            rango = RangoHistorial.Interpretar(desde, hasta);
        }
        catch (ArgumentException exception)
        {
            ModelState.AddModelError("rango", exception.Message);
            return ValidationProblem();
        }

        return Ok(await historial.ListarAsync(id, rango, ct));
    }
}
