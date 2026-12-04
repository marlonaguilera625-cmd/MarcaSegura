using System.Globalization;
using System.Security.Claims;

namespace Asistencia.Api.Controllers;

internal static class UsuarioAutenticado
{
    public static bool TryGetUsuarioId(this ClaimsPrincipal usuario, out int id) =>
        int.TryParse(usuario.FindFirstValue("sub"), NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
}
