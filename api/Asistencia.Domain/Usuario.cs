namespace Asistencia.Domain;

public enum Rol { Supervisor = 1, Empleado = 2 }

public sealed class Usuario
{
    private Usuario() { }

    public Usuario(string nombreUsuario, string nombre, string passwordHash, Rol rol, int? sitioAsignadoId)
    {
        if (!Enum.IsDefined(rol) || (rol == Rol.Empleado && sitioAsignadoId is not > 0))
            throw new ArgumentException("El empleado debe tener un sitio asignado.");

        NombreUsuario = nombreUsuario;
        Nombre = nombre;
        PasswordHash = passwordHash;
        Rol = rol;
        SitioAsignadoId = sitioAsignadoId;
    }

    public int Id { get; private set; }
    public string NombreUsuario { get; private set; } = null!;
    public string Nombre { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public Rol Rol { get; private set; }
    public int? SitioAsignadoId { get; private set; }
    public Sitio? SitioAsignado { get; private set; }
}
