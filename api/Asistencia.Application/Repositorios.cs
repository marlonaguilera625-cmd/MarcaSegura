using Asistencia.Domain;

namespace Asistencia.Application;

public interface IUsuarioRepository
{
    Task<Usuario?> BuscarPorNombreAsync(string nombreUsuario, CancellationToken ct);
    Task<Usuario?> BuscarPorIdAsync(int id, CancellationToken ct);
}

public interface ISitioRepository
{
    Task<IReadOnlyList<SitioResponse>> ListarActivosAsync(CancellationToken ct);
    Task<IReadOnlyList<SitioResponse>> ListarTodosAsync(CancellationToken ct);
    Task<Sitio?> BuscarPorIdAsync(int id, CancellationToken ct);
    Task<bool> CrearAsync(Sitio sitio, CancellationToken ct);
    Task<(CambioSitio Estado, SitioResponse? Sitio)> ActualizarAsync(int id, Sitio datos, bool? activo, CancellationToken ct);
    Task<EliminacionSitio> EliminarAsync(int id, CancellationToken ct);
}

public enum CambioSitio { Aplicado, NoEncontrado, NombreDuplicado }
public enum EliminacionSitio { Eliminado, NoEncontrado, TieneDependencias }

public interface IMarcacionRepository
{
    Task<IReadOnlyList<MarcaResumen>> ListarAsync(int empleadoId, RangoHistorial rango, CancellationToken ct);
    Task<bool> ExisteAsync(Guid id, CancellationToken ct);
    Task<Marcacion?> BuscarAsync(Guid id, int? empleadoId, CancellationToken ct);
    Task<RegistroMarcacion> CrearAsync(Marcacion marca, CancellationToken ct);
}

public enum RegistroMarcacion { Creada, Duplicada, SecuenciaInvalida, SitioNoDisponible, SitioInactivo }

public interface IJwtTokenService
{
    LoginResponse Emitir(Usuario usuario);
}
