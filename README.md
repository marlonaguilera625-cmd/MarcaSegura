<div align="center">
  <img src="docs/Evidencias_Premium/00_Logo_NovaCapital.svg" width="88" alt="Escudo de NovaCapital">

  # MarcaSegura | NovaCapital

  **Premium 1.1.0 · Liberación local código 7 · Proyecto académico UCENM**

  Proyecto Integrador 5 · Programación para Dispositivos Móviles II · UCENM
</div>

MarcaSegura conecta una aplicación .NET MAUI para Android y Windows con una API ASP.NET Core y SQL Server. El empleado registra entradas y salidas con ubicación y evidencia fotográfica. El supervisor administra sitios, consulta marcaciones y genera reportes de asistencia.

## Problema y objetivos

El registro manual de asistencia dificulta comprobar horarios, ubicaciones y el seguimiento de incidencias cuando falla la conexión. MarcaSegura centraliza la consulta de supervisión y permite que el empleado registre su jornada con GPS, selfie y confirmación por huella. Sus objetivos son conservar trazabilidad, continuar operando offline y facilitar el análisis mediante reportes CSV.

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

## Ejecución de la entrega

### Local · modalidad operativa

En el equipo de defensa abre `NovaCapital-VERSION-FINAL\02-LOCAL\INICIAR MARCASEGURA.cmd`. Reutiliza la API HTTPS en `localhost:7297` o la inicia con SQL Server LocalDB y la configuración privada de esta estación. Si hay un único Android autorizado por USB, configura `adb reverse tcp:7297 tcp:7297`. Para navegar el mapa OpenStreetMap en Android se requiere Internet. El APK local firmado es Premium 1.1.0 `versionCode 7`. Windows y Android usan la CA de demostración existente acotada a localhost.

Para configurar otro equipo, usa el SDK .NET 10, los workloads MAUI, SQL Server y un JDK y SDK Android compatibles. Configura SQL, JWT y TLS mediante variables privadas. Las migraciones y la semilla se aplican a un catálogo sintético autorizado. [Guía técnica](docs/Bono_Extra/README.md)

### Cloud · aprovisionamiento bloqueado

La arquitectura prevista usa Azure App Service Linux F1 con .NET 10, HTTPS e identidad administrada, más una base Azure SQL serverless gratuita con `AutoPause` al agotarse la cuota. El cliente cloud mantiene sus propias sesiones, caché y cola SQLite por endpoint.

En la suscripción de prueba, East US 2 rechazó F1 por cuota de instancias igual a cero y SQL Server lógico con `RegionDoesNotAllowProvisioning`. El grupo de demostración quedó vacío. No existe URL pública ni artefacto cloud verificado. El script [Publicar-Azure.ps1](docs/Bono_Extra/Publicar-Azure.ps1) comprueba la modalidad gratuita y los controles TLS cuando existe un destino autorizado. [Precios F1](https://azure.microsoft.com/en-us/pricing/details/app-service/linux/) · [Oferta gratuita Azure SQL](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-tier)

## Cumplimiento académico

| Requisito | Entregable o validación |
| --- | --- |
| F1 · API | Capas Domain, Application, Infrastructure y API. EF Core, reglas de asistencia y OpenAPI. Regresión local de API y SQL aislado comprobada. |
| F2 · JWT | Cliente HTTP tipado, SecureStorage, roles y manejo de autorización. Inicio de sesión local disponible. |
| F3 · Dispositivo | Permisos, cámara, selfie Base64, GPS, precisión, ubicación y mapa. El registro académico de personas incorpora cámara y galería. |
| F4 · Offline | Cola SQLite, recuperación de sesión vigente, sincronización, notificaciones y mensajes. |
| F5 · Pruebas y entrega | APK código 7 firmado, ejecutable Windows y pruebas documentadas. Premium 1.1.0 (código 7) está publicada en la rama principal del repositorio. |
| F6 · Informe | Documentación técnica y anexos académicos de la entrega. |
| F7 · Defensa | Demostración local preparada. La exposición y defensa individual corresponden a la sesión académica. |

## Bono extra

| Requisito | Implementación | Estado |
| --- | --- | --- |
| Mapa integrado y geocerca | Mapsui + OpenStreetMap en Huawei y Windows. Ubicación, marcadores, radio, zoom y desplazamiento. MAUI Maps se conserva para Android con Google Play Services y clave. | OpenStreetMap validado físicamente en el Huawei. Google Maps mediante MAUI Maps queda pendiente de validación en un Android compatible. |
| Biometría | Confirmación Android antes de persistir la marcación, incluida la operación offline. | Confirmación por huella validada físicamente por el operador. Los casos negativos están cubiertos por pruebas automatizadas. |
| CSV y compartir | Reporte diario por empleado, UTF‑8, formato seguro para hojas de cálculo y selector de compartir. | Excel comprobado con datos sintéticos. El operador confirmó la compartición mediante WhatsApp. |
| Cloud | Aplicación y base previstas en Azure, con separación de sesiones y datos. | Bloqueado por cuota F1 y restricción regional SQL. |

## Evidencias visuales — Bono extra Premium 1.1.0

Capturas reales del Huawei y de Excel. El mapa integrado muestra el sitio de demostración y su geocerca de **100 metros**. La captura de confirmación GPS documenta la ubicación por separado.

<table>
<tr>
<td align="center"><strong>OpenStreetMap integrado · geocerca de 100 m</strong><br><img src="docs/Evidencias_Bono_Extra/05_huawei_openstreetmap_code7.png" width="280" alt="Mapa interactivo OpenStreetMap con el sitio de demostración y la geocerca de 100 metros"></td>
<td align="center"><strong>Confirmación y precisión GPS</strong><br><img src="docs/Evidencias_Bono_Extra/03_huawei_confirmacion_gps.png" width="280" alt="Pantalla de confirmación de ubicación y precisión GPS en el Huawei"></td>
</tr>
<tr>
<td align="center"><strong>Inicio de sesión · versión oficial código 7</strong><br><img src="docs/Evidencias_Bono_Extra/04_huawei_login_code7.png" width="280" alt="Inicio de sesión de MarcaSegura Premium 1.1.0 código 7"></td>
<td align="center"><strong>Vista esquemática de la geocerca</strong><br><img src="docs/Evidencias_Bono_Extra/01_huawei_esquema_geocerca.png" width="280" alt="Vista esquemática de la geocerca en el Huawei"></td>
</tr>
<tr>
<td colspan="2" align="center"><strong>Reporte CSV con datos sintéticos abierto en Microsoft Excel</strong><br><img src="docs/Evidencias_Bono_Extra/02_excel_csv_sintetico.png" width="560" alt="Reporte de asistencia CSV con datos sintéticos abierto en Microsoft Excel"></td>
</tr>
</table>

El operador confirmó en el Huawei la autenticación por huella y el uso de WhatsApp para compartir el CSV. No hay capturas publicables disponibles de esas dos pruebas.

## Evidencias y validación

- Pruebas anteriores en 1.1.0: 47 de API, 82 móviles y 47 comprobaciones HTTP/SQL aisladas. La versión código 7 con mapa integrado aprobó 15 pruebas focalizadas y compiló para Windows Debug y Android Release. Las advertencias WinRT y AndroidX siguen registradas.
- Validación final local: iniciador ejecutado, aplicación Windows abierta, Swagger respondió HTTP 200 por HTTPS, túnel 7297 activo y versión 1.1.0 código 7 instalada en el Huawei.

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

