# API de Marca Segura

La solución usa ASP.NET Core y EF Core en .NET 10. Ejecuta los siguientes comandos desde la carpeta `api`.

## Configuración local

Crea o elige una base de datos de desarrollo dedicada. En Visual Studio, abre **Administrar secretos de usuario** en `Asistencia.Api` y agrega:

| Clave | Valor que debes configurar |
| --- | --- |
| `ConnectionStrings:Asistencia` | Cadena de tu instancia SQL Server con el nombre de la base de desarrollo y el método de autenticación autorizado. SQL Server Express local suele usar `.\SQLEXPRESS`. Usa autenticación integrada si tu usuario de Windows tiene acceso. |
| `Jwt:Issuer` | Identificador del emisor, por ejemplo `MarcaSegura.Local`. |
| `Jwt:Audience` | Identificador de la audiencia, por ejemplo `MarcaSegura.Clientes`. |
| `Jwt:SigningKey` | Clave aleatoria de 32 bytes codificada en Base64. |
| `Demo:Password` | Contraseña de prueba elegida por ti, de 12 a 1024 caracteres. Se requiere para la siembra y el restablecimiento. |

Puedes generar la clave en PowerShell con `[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))` desde PowerShell 7. También puedes usar variables de entorno con doble guion bajo en lugar del separador de configuración, por ejemplo `Jwt__SigningKey`.

## Migración, cuentas de prueba y arranque

El comando `--migrate` aplica las migraciones pendientes al destino configurado. El usuario de SQL Server necesita permiso para crear el esquema y, si la base no existe, permiso para crearla. Selecciona la base de desarrollo antes de ejecutarlo. La siembra se ejecuta por separado en Development y conserva las cuentas existentes y sus hashes.

```powershell
dotnet restore Asistencia.slnx
dotnet run --project Asistencia.Api --launch-profile https -- --migrate
dotnet run --project Asistencia.Api --launch-profile https -- --seed-demo
dotnet dev-certs https --trust
dotnet run --project Asistencia.Api --launch-profile https
```

| Usuario | Rol | Sitio asignado |
| --- | --- | --- |
| `supervisor` | Supervisor | — |
| `empleado1` | Empleado | Centro Río de Piedras |
| `empleado2` | Empleado | Centro Los Andes |
| `empleado3` | Empleado | Centro Las Palmas |
| `empleado4` | Empleado | Centro Río de Piedras |

La siembra usa `Demo:Password` para las cuentas de demostración que crea. Cada cuenta se guarda con su propio hash con sal. Estas cuentas son para una base de desarrollo.

Para restablecer las contraseñas de las cinco cuentas existentes, actualiza `Demo:Password` en **Administrar secretos de usuario** de `Asistencia.Api`, verifica que la conexión apunte a la base de desarrollo y ejecuta desde `api`:

```powershell
dotnet run --project Asistencia.Api --launch-profile https -- --reset-demo-passwords
```

El comando solo se ejecuta en Development y requiere que existan las cinco cuentas. Guarda los cinco hashes en una sola operación y conserva los roles, los sitios asignados y las marcaciones.

Abre [Swagger UI](https://localhost:7297/swagger) en Development. Ejecuta el login y copia el campo `token` en **Authorize**. También puedes usar `Asistencia.Api/Asistencia.Api.http` con una variable privada `demoPassword`.

Los parámetros `desde` y `hasta` del historial son opcionales. Una fecha `yyyy-MM-dd` delimita días inclusivos en hora de Honduras. Un instante ISO 8601 terminado en `Z` filtra por la hora UTC en que el servidor recibió las marcas. Los resultados incluyen las horas de los pares entrada–salida de cada día devuelto. Una entrada abierta no suma horas.
