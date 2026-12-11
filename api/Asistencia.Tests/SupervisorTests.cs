using Asistencia.Api.Controllers;
using Asistencia.Application;
using Asistencia.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace Asistencia.Tests;

public sealed class SupervisorTests
{
    [Fact]
    public async Task ReportPairsMarksByEmployeeAndHondurasDayAndIncludesEmployeesWithoutMarks()
    {
        var monday = new DateOnly(2026, 11, 16);
        var tuesday = monday.AddDays(1);
        var start = HoraHonduras.InicioUtc(monday);
        var repository = new Repository
        {
            Marks =
            [
                Mark(1, start.AddHours(8), TipoMarcacion.Entrada, late: true) with { Empleado = "Ana" },
                Mark(1, start.AddHours(16), TipoMarcacion.Salida, outside: true) with { Empleado = "Ana" },
                Mark(1, start.AddHours(23), TipoMarcacion.Entrada) with { Empleado = "Ana" },
                Mark(1, start.AddHours(25), TipoMarcacion.Salida),
                Mark(2, start.AddHours(9), TipoMarcacion.Entrada)
            ]
        };
        var report = await new SupervisorService(repository).ReporteAsync(monday, tuesday, default);

        Assert.Equal(new ResumenEmpleado(1, "Ana", 8, 1, 1), report[0]);
        Assert.Equal(new ResumenEmpleado(2, "Luis", 0, 0, 0), report[1]);
        Assert.Equal(new ResumenEmpleado(3, "Marta", 0, 0, 0), report[2]);
        Assert.Equal(start, repository.Range!.DispositivoDesde);
        Assert.Equal(start.AddDays(2), repository.Range.DispositivoHastaExclusivo);
    }

    [Fact]
    public async Task DailyReportCountsEntriesAndExitsWithoutPairingAcrossHondurasDates()
    {
        var day = new DateOnly(2026, 11, 16);
        var start = HoraHonduras.InicioUtc(day);
        var repository = new Repository
        {
            Marks =
            [
                Mark(1, start.AddHours(8), TipoMarcacion.Entrada, late: true) with { Empleado = "Ana" },
                Mark(1, start.AddHours(16), TipoMarcacion.Salida, outside: true) with { Empleado = "Ana" },
                Mark(1, start.AddHours(23), TipoMarcacion.Entrada) with { Empleado = "Ana" },
                Mark(1, start.AddHours(25), TipoMarcacion.Salida) with { Empleado = "Ana" }
            ]
        };
        var service = new SupervisorService(repository);
        var rows = await service.ReporteDiarioAsync(day, day.AddDays(1), default);

        Assert.Equal(new AsistenciaDiaria(1, "Ana", day, 2, 1, 8, 1, 1), rows[0]);
        Assert.Equal(new AsistenciaDiaria(1, "Ana", day.AddDays(1), 0, 1, 0, 0, 0), rows[1]);
        Assert.Equal(2, rows.Count);
        Assert.Equal(start.AddDays(2), repository.Range!.DispositivoHastaExclusivo);
        await Assert.ThrowsAsync<ArgumentException>(() => service.ReporteDiarioAsync(day, day.AddDays(-1), default));
        Assert.Empty(await new SupervisorService(new Repository()).ReporteDiarioAsync(day, day, default));
    }

    [Fact]
    public async Task TeamKeepsPagingAndFiltersAndUsesTheLocalDay()
    {
        var date = new DateOnly(2026, 11, 16);
        var repository = new Repository();
        var service = new SupervisorService(repository);
        var query = new ConsultaEquipo(3, 2, date, 2, 5);

        await service.EquipoAsync(query, default);

        Assert.Equal(query, repository.Query);
        Assert.Equal(HoraHonduras.InicioUtc(date), repository.Range!.DispositivoDesde);
        Assert.Equal(HoraHonduras.InicioUtc(date.AddDays(1)), repository.Range.DispositivoHastaExclusivo);
        await Assert.ThrowsAsync<ArgumentException>(() => service.EquipoAsync(query with { Page = int.MaxValue }, default));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ReporteAsync(date, date.AddDays(-1), default));
    }

    [Fact]
    public void MutationAndSupervisorQueriesRequireTheSupervisorRole()
    {
        Assert.Equal(nameof(Rol.Supervisor), Role(typeof(SitiosController), nameof(SitiosController.Crear)));
        Assert.Equal(nameof(Rol.Supervisor), Role(typeof(SitiosController), nameof(SitiosController.Actualizar)));
        Assert.Equal(nameof(Rol.Supervisor), Role(typeof(SitiosController), nameof(SitiosController.Eliminar)));
        Assert.Equal(nameof(Rol.Supervisor), Role(typeof(MarcacionesController), nameof(MarcacionesController.Equipo)));
        Assert.Equal(nameof(Rol.Empleado), Role(typeof(MarcacionesController), nameof(MarcacionesController.Crear)));
        Assert.Equal(nameof(Rol.Supervisor), typeof(ReportesController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
    }

    [Theory]
    [InlineData(1, 204)]
    [InlineData(2, 404)]
    [InlineData(3, 409)]
    [InlineData(4, 409)]
    public async Task SiteDeleteMapsRepositoryOutcomesToHttp(int id, int expectedStatus)
    {
        var repository = new DeleteSiteRepository();
        var controller = new SitiosController(new SitioService(repository));

        var result = await controller.Eliminar(id, default);
        if (expectedStatus == 409)
        {
            var conflict = Assert.IsType<ObjectResult>(result);
            Assert.Equal(409, conflict.StatusCode);
            Assert.Contains("desactivarlo", Assert.IsType<ProblemDetails>(conflict.Value).Title);
        }
        else
        {
            Assert.Equal(expectedStatus, Assert.IsAssignableFrom<StatusCodeResult>(result).StatusCode);
        }
        Assert.Equal(id, repository.RequestedId);
    }

    private sealed class DeleteSiteRepository : ISitioRepository
    {
        public int RequestedId { get; private set; }

        public Task<EliminacionSitio> EliminarAsync(int id, CancellationToken ct)
        {
            RequestedId = id;
            return Task.FromResult(id switch
            {
                1 => EliminacionSitio.Eliminado,
                3 => EliminacionSitio.TieneDependencias, // Marcaciones.
                4 => EliminacionSitio.TieneDependencias, // Empleados asignados.
                _ => EliminacionSitio.NoEncontrado
            });
        }

        public Task<IReadOnlyList<SitioResponse>> ListarActivosAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<SitioResponse>> ListarTodosAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<Sitio?> BuscarPorIdAsync(int id, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> CrearAsync(Sitio sitio, CancellationToken ct) => throw new NotSupportedException();
        public Task<(CambioSitio Estado, SitioResponse? Sitio)> ActualizarAsync(int id, Sitio datos, bool? activo, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    [Fact]
    public void SiteUpdateUsesTheSameValidationAndCanDisableAnExistingSite()
    {
        var invalid = new ActualizarSitioRequest
        {
            Nombre = "Centro", Direccion = "Calle", Latitud = 15, Longitud = -88, RadioMetros = 100,
            HoraEntrada = new TimeOnly(9, 0), HoraSalida = new TimeOnly(8, 0), ToleranciaMin = 0
        };
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(invalid, new ValidationContext(invalid), errors, true));
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(invalid.HoraSalida)));

        var site = new Sitio("Centro", "Calle", 15, -88, 100, new TimeOnly(8, 0), new TimeOnly(17, 0), 0);
        var update = new Sitio("Centro nuevo", "Calle nueva", 16, -87, 250, new TimeOnly(9, 0), new TimeOnly(18, 0), 10);
        site.Actualizar(update, false);
        Assert.False(site.Activo);
        Assert.Equal("Centro nuevo", site.Nombre);
        Assert.Equal(250, site.RadioMetros);
        site.Actualizar(update, null);
        Assert.False(site.Activo);
    }

    private static string? Role(Type controller, string action) =>
        controller.GetMethod(action)?.GetCustomAttribute<AuthorizeAttribute>()?.Roles;

    private static MarcaEquipo Mark(int owner, DateTime time, TipoMarcacion type, bool late = false, bool outside = false) =>
        new(owner, "", "", new MarcaResumen(Guid.NewGuid(), 1, type, time, time, 15, -88, 10,
            100, !outside, late, outside ? "Revisión" : null));

    private sealed class Repository : ISupervisorRepository
    {
        public IReadOnlyList<MarcaEquipo> Marks { get; init; } = [];
        public RangoHistorial? Range { get; private set; }
        public ConsultaEquipo? Query { get; private set; }

        public Task<PaginaEquipo> EquipoAsync(ConsultaEquipo query, RangoHistorial range, CancellationToken ct)
        {
            Query = query;
            Range = range;
            return Task.FromResult(new PaginaEquipo([], query.Page, query.PageSize, 0));
        }

        public Task<IReadOnlyList<EmpleadoReporte>> EmpleadosAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EmpleadoReporte>>([new(1, "Ana"), new(2, "Luis"), new(3, "Marta")]);

        public Task<IReadOnlyList<MarcaEquipo>> MarcasReporteAsync(RangoHistorial range, CancellationToken ct)
        {
            Range = range;
            return Task.FromResult(Marks);
        }
    }
}
