using Asistencia.Application;
using Asistencia.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Asistencia.Api.Controllers;

[ApiController]
[Route("api/sitios")]
public sealed class SitiosController(SitioService sitios) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SitioResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<SitioResponse>>> Listar(CancellationToken ct, [FromQuery] bool incluirInactivos = false)
    {
        if (incluirInactivos && !User.IsInRole(nameof(Rol.Supervisor)))
            return Forbid();
        return Ok(incluirInactivos ? await sitios.ListarTodosAsync(ct) : await sitios.ListarAsync(ct));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<SitioResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SitioResponse>> Obtener(int id, CancellationToken ct)
    {
        var sitio = await sitios.BuscarActivoAsync(id, ct);
        return sitio is null ? NotFound() : Ok(sitio);
    }

    [Authorize(Roles = nameof(Rol.Supervisor))]
    [HttpPost]
    [ProducesResponseType<SitioResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SitioResponse>> Crear(CrearSitioRequest request, CancellationToken ct)
    {
        var sitio = await sitios.CrearAsync(request, ct);
        return sitio is null
            ? Problem(statusCode: 409, title: "Ya existe un sitio con ese nombre.")
            : CreatedAtAction(nameof(Obtener), new { id = sitio.Id }, sitio);
    }

    [Authorize(Roles = nameof(Rol.Supervisor))]
    [HttpPut("{id:int}")]
    [ProducesResponseType<SitioResponse>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    [ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<SitioResponse>> Actualizar(int id, ActualizarSitioRequest request, CancellationToken ct)
    {
        var (estado, sitio) = await sitios.ActualizarAsync(id, request, ct);
        return estado switch
        {
            CambioSitio.Aplicado => Ok(sitio),
            CambioSitio.NombreDuplicado => Problem(statusCode: 409, title: "Ya existe un sitio con ese nombre."),
            _ => NotFound()
        };
    }

    [Authorize(Roles = nameof(Rol.Supervisor))]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Eliminar(int id, CancellationToken ct) =>
        await sitios.EliminarAsync(id, ct) switch
        {
            EliminacionSitio.Eliminado => NoContent(),
            EliminacionSitio.NoEncontrado => NotFound(),
            _ => Problem(statusCode: 409,
                title: "El sitio tiene marcaciones o empleados asignados. Puedes desactivarlo en su lugar.")
        };
}
