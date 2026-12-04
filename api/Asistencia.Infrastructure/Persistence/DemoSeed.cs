using System.Data;
using Asistencia.Application.Security;
using Asistencia.Domain;
using Microsoft.EntityFrameworkCore;

namespace Asistencia.Infrastructure.Persistence;

public sealed class DemoSeed(AsistenciaDbContext db, IPasswordService passwords)
{
    private static readonly (string Usuario, string Nombre, Rol Rol, int? IndiceSitio)[] Cuentas =
    [
        ("supervisor", "Supervisor de prueba", Rol.Supervisor, null),
        ("empleado1", "Empleado de prueba 1", Rol.Empleado, 0),
        ("empleado2", "Empleado de prueba 2", Rol.Empleado, 1),
        ("empleado3", "Empleado de prueba 3", Rol.Empleado, 2),
        ("empleado4", "Empleado de prueba 4", Rol.Empleado, 0)
    ];

    public async Task AplicarAsync(string password, CancellationToken ct = default)
    {
        ValidarPassword(password);

        var horaEntrada = new TimeOnly(8, 0);
        var horaSalida = new TimeOnly(17, 0);
        Sitio[] sitios =
        [
            new("Centro Río de Piedras", "Barrio Río de Piedras, San Pedro Sula", 15.5045, -88.0417, 100, horaEntrada, horaSalida, 10),
            new("Centro Los Andes", "Colonia Los Andes, San Pedro Sula", 15.5170, -88.0379, 100, horaEntrada, horaSalida, 10),
            new("Centro Las Palmas", "Barrio Las Palmas, San Pedro Sula", 15.4915, -88.0267, 100, horaEntrada, horaSalida, 10)
        ];

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        for (var i = 0; i < sitios.Length; i++)
        {
            var nombre = sitios[i].Nombre;
            var existente = await db.Sitios.SingleOrDefaultAsync(s => s.Nombre == nombre, ct);
            if (existente is null)
                db.Sitios.Add(sitios[i]);
            else
                sitios[i] = existente;
        }
        await db.SaveChangesAsync(ct);

        foreach (var cuenta in Cuentas)
        {
            if (!await db.Usuarios.AnyAsync(u => u.NombreUsuario == cuenta.Usuario, ct))
            {
                int? sitioId = cuenta.IndiceSitio is int indice ? sitios[indice].Id : null;
                db.Usuarios.Add(new Usuario(cuenta.Usuario, cuenta.Nombre, passwords.Hash(password), cuenta.Rol, sitioId));
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task RestablecerPasswordsAsync(string password, CancellationToken ct = default)
    {
        ValidarPassword(password);

        var nombres = Cuentas.Select(cuenta => cuenta.Usuario).ToArray();
        var usuarios = await db.Usuarios.Where(usuario => nombres.Contains(usuario.NombreUsuario)).ToListAsync(ct);
        if (usuarios.Count != nombres.Length)
            throw new InvalidOperationException("Deben existir las cinco cuentas de demostración para restablecer sus contraseñas.");

        foreach (var usuario in usuarios)
            db.Entry(usuario).Property(u => u.PasswordHash).CurrentValue = passwords.Hash(password);

        await db.SaveChangesAsync(ct);
    }

    private static void ValidarPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length is < 12 or > 1024)
            throw new InvalidOperationException("Demo:Password debe tener entre 12 y 1024 caracteres.");
    }
}
