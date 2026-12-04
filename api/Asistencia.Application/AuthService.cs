using Asistencia.Application.Security;

namespace Asistencia.Application;

public sealed class AuthService(IUsuarioRepository usuarios, IPasswordService passwords, IJwtTokenService jwt)
{
    // Ejecuta la verificación de hash también cuando el usuario no existe.
    private static readonly string PasswordInexistente = Guid.NewGuid().ToString();
    private static string? hashInexistente;

    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var usuario = await usuarios.BuscarPorNombreAsync(request.NombreUsuario.Trim(), ct);
        var hash = usuario?.PasswordHash ?? LazyInitializer.EnsureInitialized(ref hashInexistente,
            () => passwords.Hash(PasswordInexistente));
        var verificacion = passwords.Verify(request.Password, hash);
        return usuario is null || verificacion == PasswordCheck.Failed ? null : jwt.Emitir(usuario);
    }

    public async Task<PerfilResponse?> PerfilAsync(int id, CancellationToken ct)
    {
        var usuario = await usuarios.BuscarPorIdAsync(id, ct);
        return usuario is null ? null : new PerfilResponse(usuario.Id, usuario.NombreUsuario, usuario.Nombre,
            usuario.Rol, usuario.SitioAsignado is null ? null : SitioResponse.De(usuario.SitioAsignado));
    }
}
