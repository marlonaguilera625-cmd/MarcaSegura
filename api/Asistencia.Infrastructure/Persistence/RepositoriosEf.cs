using Asistencia.Application;
using Asistencia.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Asistencia.Infrastructure.Persistence;

internal sealed class UsuarioRepository(AsistenciaDbContext db) : IUsuarioRepository
{
    public Task<Usuario?> BuscarPorNombreAsync(string nombreUsuario, CancellationToken ct) =>
        db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.NombreUsuario == nombreUsuario, ct);

    public Task<Usuario?> BuscarPorIdAsync(int id, CancellationToken ct) =>
        db.Usuarios.AsNoTracking().Include(u => u.SitioAsignado).SingleOrDefaultAsync(u => u.Id == id, ct);
}

internal sealed class SitioRepository(AsistenciaDbContext db) : ISitioRepository
{
    public Task<IReadOnlyList<SitioResponse>> ListarActivosAsync(CancellationToken ct) =>
        ListarAsync(db.Sitios.Where(s => s.Activo), ct);

    public Task<IReadOnlyList<SitioResponse>> ListarTodosAsync(CancellationToken ct) => ListarAsync(db.Sitios, ct);

    private static async Task<IReadOnlyList<SitioResponse>> ListarAsync(IQueryable<Sitio> sitios, CancellationToken ct) =>
        await sitios.AsNoTracking().OrderBy(s => s.Nombre)
            .Select(s => new SitioResponse(s.Id, s.Nombre, s.Direccion, s.Latitud, s.Longitud,
                s.RadioMetros, s.HoraEntrada, s.HoraSalida, s.ToleranciaMin, s.Activo)).ToListAsync(ct);

    public Task<Sitio?> BuscarPorIdAsync(int id, CancellationToken ct) =>
        db.Sitios.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct);

    public async Task<bool> CrearAsync(Sitio sitio, CancellationToken ct)
    {
        db.Sitios.Add(sitio);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(sitio).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<(CambioSitio Estado, SitioResponse? Sitio)> ActualizarAsync(int id, Sitio datos, bool? activo, CancellationToken ct)
    {
        var sitio = await db.Sitios.SingleOrDefaultAsync(s => s.Id == id, ct);
        if (sitio is null)
            return (CambioSitio.NoEncontrado, null);
        sitio.Actualizar(datos, activo);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return (CambioSitio.NoEncontrado, null);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return (CambioSitio.NombreDuplicado, null);
        }
        return (CambioSitio.Aplicado, SitioResponse.De(sitio));
    }

    public async Task<EliminacionSitio> EliminarAsync(int id, CancellationToken ct)
    {
        var sitio = db.Sitios.Where(s => s.Id == id);
        try
        {
            var eliminados = await sitio
                .Where(s => !db.Marcaciones.Any(m => m.SitioId == s.Id)
                    && !db.Usuarios.Any(u => u.SitioAsignadoId == s.Id))
                .ExecuteDeleteAsync(ct);
            if (eliminados != 0)
                return EliminacionSitio.Eliminado;
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            // Las FK restrictivas también protegen frente a asignaciones o marcas concurrentes.
            return EliminacionSitio.TieneDependencias;
        }

        return await sitio.AnyAsync(ct) ? EliminacionSitio.TieneDependencias : EliminacionSitio.NoEncontrado;
    }
}

internal sealed class MarcacionRepository(AsistenciaDbContext db) : IMarcacionRepository
{
    private const string ClaveForaneaSitio = "\"FK_Marcaciones_Sitios_SitioId\"";

    public Task<bool> ExisteAsync(Guid id, CancellationToken ct) =>
        db.Marcaciones.AnyAsync(m => m.Id == id, ct);

    public Task<Marcacion?> BuscarAsync(Guid id, int? empleadoId, CancellationToken ct) =>
        db.Marcaciones.AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == id && (empleadoId == null || m.EmpleadoId == empleadoId), ct);

    public async Task<RegistroMarcacion> CrearAsync(Marcacion marca, CancellationToken ct)
    {
        var fecha = DateOnly.FromDateTime(HoraHonduras.Local(marca.FechaHoraDispositivo));
        var inicio = HoraHonduras.InicioUtc(fecha);
        var fin = HoraHonduras.InicioUtc(fecha.AddDays(1));

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        // Serializa los registros del mismo empleado hasta confirmar o deshacer la transacción.
        await db.Database.SqlQuery<int>(
            $"SELECT Id AS [Value] FROM Usuarios WITH (UPDLOCK) WHERE Id = {marca.EmpleadoId}").SingleAsync(ct);

        if (await ExisteAsync(marca.Id, ct))
            return RegistroMarcacion.Duplicada;

        // Hold the site read lock until commit, so an UPDATE of Activo cannot overtake acceptance.
        var estados = await db.Database.SqlQuery<int>(
            $"SELECT CONVERT(int, Activo) AS [Value] FROM dbo.Sitios WITH (HOLDLOCK, ROWLOCK) WHERE Id = {marca.SitioId}")
            .ToListAsync(ct);
        if (estados.Count == 0)
            return RegistroMarcacion.SitioNoDisponible;
        if (estados[0] == 0)
            return RegistroMarcacion.SitioInactivo;

        var jornada = await db.Marcaciones.Where(m => m.EmpleadoId == marca.EmpleadoId
                && m.FechaHoraDispositivo >= inicio && m.FechaHoraDispositivo < fin)
            .Select(m => new { m.Id, m.FechaHoraDispositivo, m.Tipo }).ToListAsync(ct);

        var ordenadas = jornada.OrderBy(m => m.FechaHoraDispositivo).ThenBy(m => m.Id).ToList();
        var indice = ordenadas.FindIndex(m => m.FechaHoraDispositivo > marca.FechaHoraDispositivo
            || (m.FechaHoraDispositivo == marca.FechaHoraDispositivo && m.Id.CompareTo(marca.Id) > 0));
        if (indice < 0)
            indice = ordenadas.Count;

        var previa = indice > 0 ? ordenadas[indice - 1].Tipo : (TipoMarcacion?)null;
        var siguiente = indice < ordenadas.Count ? ordenadas[indice].Tipo : (TipoMarcacion?)null;
        if (!Marcacion.PuedeAlternar(marca.Tipo, previa)
            || (siguiente is { } tipoSiguiente && !Marcacion.PuedeAlternar(tipoSiguiente, marca.Tipo)))
            return RegistroMarcacion.SecuenciaInvalida;

        db.Entry(marca).State = EntityState.Added;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(marca).State = EntityState.Detached;
            return RegistroMarcacion.Duplicada;
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: 547 } sql
            && sql.Errors.Cast<SqlError>().Any(error =>
                error.Number == 547 && error.Message.Contains(ClaveForaneaSitio, StringComparison.Ordinal)))
        {
            db.Entry(marca).State = EntityState.Detached;
            return RegistroMarcacion.SitioNoDisponible;
        }

        await transaccion.CommitAsync(ct);
        return RegistroMarcacion.Creada;
    }

    public async Task<IReadOnlyList<MarcaResumen>> ListarAsync(int empleadoId, RangoHistorial rango, CancellationToken ct)
    {
        var query = db.Marcaciones.AsNoTracking().Where(m => m.EmpleadoId == empleadoId);
        if (rango.DispositivoDesde is { } inicio)
            query = query.Where(m => m.FechaHoraDispositivo >= inicio);
        if (rango.DispositivoHastaExclusivo is { } fin)
            query = query.Where(m => m.FechaHoraDispositivo < fin);
        if (rango.ServidorDesde is { } recibidoDesde)
            query = query.Where(m => m.FechaHoraServidor >= recibidoDesde);
        if (rango.ServidorHastaInclusivo is { } recibidoHasta)
            query = query.Where(m => m.FechaHoraServidor <= recibidoHasta);

        return await query.Select(m => new MarcaResumen(m.Id, m.SitioId, m.Tipo, m.FechaHoraDispositivo,
            m.FechaHoraServidor, m.Latitud, m.Longitud, m.PrecisionMetros, m.DistanciaSitioM,
            m.DentroGeocerca, m.LlegadaTarde, m.Observacion)).ToListAsync(ct);
    }
}
