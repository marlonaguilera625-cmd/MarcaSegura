<div align="center">
  <img src="docs/Evidencias_Premium/00_Logo_NovaCapital.svg" width="88" alt="Escudo de NovaCapital">

  # MarcaSegura | NovaCapital

  **Premium 1.0.0 · Sistema corporativo de control de asistencia**

  Proyecto Integrador 5 · Programación para Dispositivos Móviles II · UCENM
</div>

MarcaSegura conecta una aplicación .NET MAUI para Android y Windows con una API ASP.NET Core y SQL Server. El empleado registra entradas y salidas con ubicación y evidencia fotográfica. El supervisor administra sitios, consulta marcaciones y genera reportes de asistencia.

## Galería Premium

Capturas reales del entorno de defensa. Las franjas opacas cubren datos de personas o ubicación. La captura offline muestra el estado del panel sin Internet. El resultado de sincronización visible documenta la actualización del historial con cero envíos y cero rechazos.

<table>
<tr>
<td align="center"><strong>Windows · Inicio de sesión</strong><br><img src="docs/Evidencias_Premium/01_windows_login.jpg" width="620" alt="Windows · Inicio de sesión"></td>
<td align="center"><strong>Windows · Panel de supervisor</strong><br><img src="docs/Evidencias_Premium/02_windows_supervisor.jpg" width="620" alt="Windows · Panel de supervisor"></td>
</tr>
<tr>
<td align="center"><strong>Windows · Administración de sitios</strong><br><img src="docs/Evidencias_Premium/03_windows_sitios.jpg" width="620" alt="Windows · Administración de sitios"></td>
<td align="center"><strong>Windows · Equipo y filtros</strong><br><img src="docs/Evidencias_Premium/04_windows_equipo.png" width="620" alt="Windows · Equipo y filtros"></td>
</tr>
<tr>
<td align="center"><strong>Windows · Reporte de asistencia</strong><br><img src="docs/Evidencias_Premium/05_windows_reportes.jpg" width="620" alt="Windows · Reporte de asistencia"></td>
<td align="center"><strong>Windows · Registro de personas</strong><br><img src="docs/Evidencias_Premium/06_windows_registro_personas.png" width="620" alt="Windows · Registro de personas"></td>
</tr>
<tr>
<td align="center"><strong>Huawei · Empleado, ubicación y geocerca</strong><br><img src="docs/Evidencias_Premium/07_android_empleado_geocerca.png" width="245" alt="Huawei · Empleado, ubicación y geocerca"></td>
<td align="center"><strong>Huawei · Historial de marcaciones</strong><br><img src="docs/Evidencias_Premium/08_android_historial.png" width="245" alt="Huawei · Historial de marcaciones"></td>
</tr>
<tr>
<td align="center"><strong>Huawei · Historial actualizado y resultado de sincronización</strong><br><img src="docs/Evidencias_Premium/09_android_sincronizacion.png" width="245" alt="Huawei · Historial actualizado y resultado de sincronización"></td>
<td align="center"><strong>Huawei · Panel activo sin Internet</strong><br><img src="docs/Evidencias_Premium/10_android_offline.png" width="245" alt="Huawei · Panel activo sin Internet"></td>
</tr>
<tr>
<td align="center"><strong>Huawei · Detalle de marcación sincronizada, con precisión GPS</strong><br><img src="docs/Evidencias_Premium/11_android_detalle.png" width="245" alt="Huawei · Detalle de marcación sincronizada, con precisión GPS"></td>
<td align="center"><strong>Huawei · Permiso de ubicación de Android</strong><br><img src="docs/Evidencias_Premium/12_android_permiso_gps.png" width="245" alt="Huawei · Permiso de ubicación de Android"></td>
</tr>
</table>

## Funcionalidades

| Área | Alcance |
| --- | --- |
| Acceso | Autenticación, roles de empleado y supervisor, cierre de sesión y recuperación de una sesión local vigente. |
| Asistencia | Sitio asignado, alternancia de entrada y salida, GPS, precisión, geocerca y selfie de asistencia tomada con cámara. Una marcación fuera de zona requiere observación. |
| Historial | Filtros por semana, tipo y estado, detalle, visualización de la evidencia y apertura del mapa. Las operaciones locales de edición o descarte dependen del estado de la marcación. |
| Supervisión | Sitios activos e inactivos, gestión de geocercas y horarios, consulta del equipo y reportes de horas trabajadas, llegadas tardías y marcaciones fuera de zona. |
| Registro de personas | Módulo académico local con cámara o galería, coordenadas y persistencia en SQLite. La galería pertenece a este módulo. |
| Avisos | Mensajes de operación, recordatorios locales y resultado de sincronización en Android. |

## Arquitectura y tecnologías

```mermaid
flowchart LR
    UI["Android / Windows · MAUI, XAML, MVVM"] <--> LOCAL[("SQLite local")]
    UI -->|"REST · HTTPS · JWT"| API["ASP.NET Core Web API"]
    API --> APP["Asistencia.Application"]
    APP --> DOMAIN["Asistencia.Domain"]
    API --> INFRA["Asistencia.Infrastructure · EF Core"]
    INFRA --> APP
    INFRA --> DB[("SQL Server")]
```

- [Aplicación móvil](app/MarcaSegura.Mobile) · .NET 10, C#, MAUI, CommunityToolkit.Maui, CommunityToolkit.Mvvm, SQLite y notificaciones locales en Android.
- [API](api/Asistencia.Api) · Controladores REST, autorización por roles y Swagger en desarrollo. [Infraestructura](api/Asistencia.Infrastructure) · EF Core, migraciones y repositorios SQL Server.
- Pruebas xUnit en [app](app/MarcaSegura.Mobile.Tests) y [API](api/Asistencia.Tests).

## Sesión offline y sincronización

Con una sesión de empleado vigente y el sitio disponible localmente, la app puede recuperar el acceso tras un arranque en frío, consultar el historial local y guardar marcaciones pendientes en SQLite. El inicio de una sesión nueva requiere la API. Las sesiones expiradas o cerradas quedan fuera de este flujo.

Al recuperar conectividad, la cola se sincroniza por HTTPS. Los identificadores de marcación permiten reintentos sin duplicar registros. Los conflictos se reflejan en el estado local. La validación oficial de alternancia, geocerca y disponibilidad del sitio se realiza en el servidor.

## Seguridad y privacidad

- JWT y controles de autorización en la API. La app conserva la sesión mediante SecureStorage.
- Release de producción exige un endpoint HTTPS explícito. La variante Android de defensa usa una CA acotada a `localhost` y el túnel USB de ADB. La vista previa de Windows Debug confía en la CA de defensa solo para `https://localhost:7297`.
- Mantén la configuración local, contraseñas, claves, keystores, certificados privados y bases de datos fuera de Git. Usa datos sintéticos y evita publicar fotografías identificables o coordenadas sensibles.

## Ejecución

### En el equipo de defensa

Abre el acceso directo **NovaCapital - MarcaSegura** desde el escritorio. La copia local `NovaCapital-FINAL-1.0.0` incluye **Iniciar API.cmd** para operar solo el backend. El entorno de defensa conserva el catálogo sintético existente.

En Android, usa la instalación Premium corregida de `com.marcasegura.mobile.demo`. Con el teléfono autorizado y el backend en marcha, ejecuta:

```powershell
adb devices -l
adb reverse tcp:7297 tcp:7297
adb reverse --list
```

### Desde el código fuente

Requiere SDK .NET 10 o compatible con ese destino, workloads MAUI de Windows y Android y sus SDK. Para la API configura SQL Server, JWT y HTTPS mediante variables de entorno o User Secrets. Aplica migraciones y semilla solo en un catálogo autorizado de demostración.

```powershell
dotnet build api/Asistencia.Api/Asistencia.Api.csproj
dotnet build app/MarcaSegura.Mobile/MarcaSegura.Mobile.csproj -f net10.0-windows10.0.19041.0
dotnet test app/MarcaSegura.Mobile.Tests/MarcaSegura.Mobile.Tests.csproj
```

Windows Debug usa por defecto `http://localhost:5073` para desarrollo. Para la vista previa HTTPS de defensa, compila con `-p:MarcaSeguraWindowsPreviewCa=<CA pública DER existente>`. Android Release de defensa usa `-p:MarcaSeguraDemoCa=<CA pública DER existente>`. En producción, configura `MarcaSeguraApiUrl` con el endpoint HTTPS definitivo. Los ejecutables y el APK firmado se conservan en el paquete local.

## Validación comprobada

| Verificación | Resultado |
| --- | --- |
| Compilación de la versión Premium respaldada | Windows Debug, 0 errores y 57 advertencias WinRT. Android Release, 0 errores y 0 advertencias en la compilación anterior al ajuste final de Android. |
| Regresión móvil anterior al ajuste final | 71/71 pruebas xUnit aprobadas. |
| Publicación documental | API de demostración con Swagger HTTP 200 por HTTPS. Huawei GLA-LX3 con el paquete instalado `1.0.0`, código 5. |
| Evidencias actuales | Capturas de los ejecutables aprobados. Los escenarios visibles se identifican en la galería. |


## Candidata 1.1.0 · Bono extra

Trabajo independiente en la rama `feature/bono-extra`. La candidata integra mapa y geocerca en Android con alternativa local, confirmación biométrica y exportación CSV del reporte diario. El despliegue Azure requiere infraestructura habilitada y aceptación desde Android. La galería de 1.0.0 conserva su valor histórico.

Consulta el [manual del bono](docs/Bono_Extra/README.md) y la [carpeta de evidencias nuevas](docs/Evidencias_Bono_Extra/).

## Documentación académica

- [Enunciado Proyecto 5 de UCENM](docs/Proyecto-5-PDM2-UCENM.docx).
- La sección histórica conserva los criterios y las evidencias originales de la Tarea 9.

## Tarea 9 — Cámara, fotografía y geolocalización

![.NET MAUI](https://img.shields.io/badge/.NET%20MAUI-10-512BD4) ![C%23](https://img.shields.io/badge/C%23-MVVM-6366F1) ![SQLite](https://img.shields.io/badge/SQLite-local-0F172A) ![Android](https://img.shields.io/badge/Android-dispositivo%20físico-10B981)

El módulo **Registro de personas** permite guardar en el dispositivo el nombre, la fotografía y la ubicación de una persona. Luego muestra los registros de la cuenta activa y permite abrir sus coordenadas en la aplicación de mapas.

**Objetivo académico.** Integrar cámara, galería, permisos y ubicación de Android en un formulario .NET MAUI, y comprobar la persistencia local de fotografías y coordenadas con SQLite.

### Tecnologías y arquitectura MVVM

.NET 10 y C# sustentan el módulo. .NET MAUI y XAML proporcionan la interfaz y el acceso a las funciones del dispositivo. CommunityToolkit.Mvvm conecta propiedades observables y comandos a la vista. sqlite-net-pcl proporciona la persistencia local y xUnit cubre los casos automatizados.

| Componente | Responsabilidad |
| --- | --- |
| [PersonasPage.xaml](app/MarcaSegura.Mobile/Views/PersonasPage.xaml) | Formulario, mensajes, vista previa y lista con miniaturas. |
| [PersonasModel.cs](app/MarcaSegura.Mobile/ViewModels/PersonasModel.cs) | Comandos para tomar o elegir una foto, obtener ubicación, guardar, cargar registros y abrir el mapa. |
| [PersonaLocal.cs](app/MarcaSegura.Mobile/Models/PersonaLocal.cs) | Modelo que reúne el nombre, la foto en Base64, las coordenadas y el identificador de la cuenta. |
| [PersonaDeviceCapture.cs](app/MarcaSegura.Mobile/Services/PersonaDeviceCapture.cs) y [PersonasStore.cs](app/MarcaSegura.Mobile/Services/PersonasStore.cs) | Acceso a cámara, galería y ubicación, y almacenamiento y lectura en SQLite. |

### Permisos y flujo del registro

1. **Permisos.** El [manifiesto de Android](app/MarcaSegura.Mobile/Platforms/Android/AndroidManifest.xml) declara `CAMERA`, `ACCESS_FINE_LOCATION` y `ACCESS_COARSE_LOCATION`. Para cámara y ubicación en uso, el servicio llama a `Permissions.CheckStatusAsync` y, si hace falta, a `Permissions.RequestAsync`. Si se deniega el acceso, la pantalla informa cómo habilitarlo en Ajustes. Para cámara también indica la opción de galería.
2. **Fotografía.** Los botones **Tomar foto** y **Galería** usan `MediaPicker.Default.CapturePhotoAsync` y `MediaPicker.Default.PickPhotoAsync`. El control XAML `Image` muestra la vista previa.
3. **Ubicación.** `Geolocation.Default.GetLocationAsync` solicita una ubicación de alta precisión, con un límite de 20 segundos. El formulario muestra la latitud y la longitud obtenidas.
4. **Validación y guardado.** El servicio exige nombre, foto con contenido y coordenadas presentes, finitas y dentro de los rangos geográficos. `Convert.ToBase64String` codifica la foto. SQLite guarda `FotoBase64`, `Latitud` y `Longitud` en el registro de la persona en `personas.db3`, dentro del directorio de datos de la aplicación.
5. **Consulta y mapa.** La lista recupera los registros asociados a la cuenta activa. `Convert.FromBase64String` reconstruye los bytes para mostrar las miniaturas en controles `Image`. **Ver mapa** pasa las coordenadas guardadas a `Map.Default.OpenAsync`.

### Paleta del módulo

| Color | Hexadecimal |
| --- | --- |
| Azul noche | `#0F172A` |
| Índigo | `#6366F1` |
| Cian | `#06B6D4` |
| Esmeralda | `#10B981` |
| Fondo | `#F1F5F9` |

### 📱 Evidencias de funcionamiento en Android

Capturas de un teléfono Android físico. Las copias muestran la interfaz y cubren los datos personales, las fotografías identificables y la información de ubicación. Las evidencias 06 y 07 muestran las solicitudes del sistema. La evidencia 04 muestra el botón **Ver mapa**. Queda pendiente una captura del mapa abierto con una ubicación de prueba, así como capturas del mensaje tras denegar permisos y del selector de galería si se requiere acreditar visualmente esos flujos.

<table>
<tr>
<td align="center"><strong>Acceso al módulo de personas</strong><br><img src="docs/Evidencias_MarcaSegura_Tarea9/tarea9-publica/01_acceso_modulo.png" width="230" alt="Acceso al módulo de personas"></td>
<td align="center"><strong>Confirmación de guardado local</strong><br><img src="docs/Evidencias_MarcaSegura_Tarea9/tarea9-publica/02_confirmacion_guardado.png" width="230" alt="Confirmación de guardado local"></td>
<td align="center"><strong>Vista previa y ubicación (datos ocultos)</strong><br><img src="docs/Evidencias_MarcaSegura_Tarea9/tarea9-publica/03_fotografia_geolocalizacion.png" width="230" alt="Vista previa y ubicación (datos ocultos)"></td>
</tr>
<tr>
<td align="center"><strong>Registros guardados y botón Ver mapa</strong><br><img src="docs/Evidencias_MarcaSegura_Tarea9/tarea9-publica/04_personas_registradas.png" width="230" alt="Registros guardados y botón Ver mapa"></td>
<td align="center"><strong>Validación de fotografía obligatoria</strong><br><img src="docs/Evidencias_MarcaSegura_Tarea9/tarea9-publica/05_validacion_fotografia.png" width="230" alt="Validación de fotografía obligatoria"></td>
<td align="center"><strong>Solicitud del permiso de cámara</strong><br><img src="docs/Evidencias_MarcaSegura_Tarea9/tarea9-publica/06_permiso_camara.png" width="230" alt="Solicitud del permiso de cámara"></td>
</tr>
<tr>
<td align="center"><strong>Solicitud del permiso de ubicación</strong><br><img src="docs/Evidencias_MarcaSegura_Tarea9/tarea9-publica/07_permiso_ubicacion.png" width="230" alt="Solicitud del permiso de ubicación"></td>
</tr>
</table>

### Resultados de compilación y pruebas

| Tipo de verificación | Resultado |
| --- | --- |
| Compilación Windows Debug, resultado histórico reportado | 0 errores y 58 advertencias. |
| Compilación Android Debug, resultado histórico reportado | 0 errores y 0 advertencias. |
| Pruebas automatizadas, resultado histórico reportado | 26 aprobadas. Se reportaron 9 casos nuevos de la Tarea 9. |
| Código de pruebas, revisado en esta auditoría | [PersonasTests.cs](app/MarcaSegura.Mobile/Tests/PersonasTests.cs) contiene 9 casos sobre recuperación de foto y coordenadas al reabrir SQLite, aislamiento por cuenta y validación. |
| Pruebas funcionales, resultado histórico reportado | Realizadas en un teléfono Android físico. La galería documenta las pantallas disponibles. |

La revisión de código y capturas se realizó en modo de solo lectura. Las cifras de compilación y ejecución corresponden a los resultados históricos reportados.

### Cumplimiento de la rúbrica

| Criterio | Puntaje máximo | Estado técnico y evidencia |
| --- | ---: | --- |
| Permisos declarados y solicitados correctamente | 0.70 | Verificado en manifiesto, servicio y manejo de errores. Capturas 06 y 07. |
| Captura o selección de fotografía | 0.80 | Ambas operaciones y la vista previa se verificaron en el código. Capturas 01, 03 y 05. |
| Conversión a Base64 y almacenamiento en SQLite | 0.80 | Verificado en el código de persistencia y recuperación. Caso automatizado de reapertura. Capturas 02 y 04. |
| Geolocalización y apertura en el mapa | 0.70 | Verificado en el código de geolocalización, persistencia y apertura. Capturas 03, 04 y 07. Falta la captura del mapa abierto. |
| **Total** | **3.00** | Puntaje máximo de la rúbrica. La calificación corresponde al catedrático. |

