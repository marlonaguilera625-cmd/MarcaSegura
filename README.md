# Marca Segura

Proyecto Integrador 5 de Programación para Dispositivos Móviles II. La fase inicial establece la base .NET 10 para una aplicación .NET MAUI y una API ASP.NET Core con Clean Architecture.

## Estructura

| Ruta | Propósito | Referencias directas |
| --- | --- | --- |
| `app/MarcaSegura.Mobile` | Aplicación MAUI para Android y Windows | — |
| `api/Asistencia.Domain` | Dominio | — |
| `api/Asistencia.Application` | Casos de uso y contratos | Domain |
| `api/Asistencia.Infrastructure` | Implementaciones de infraestructura y persistencia | Application |
| `api/Asistencia.Api` | ASP.NET Core Web API y composición de servicios | Application, Infrastructure |
| `api/Asistencia.Tests` | Proyecto de pruebas unitarias xUnit | Domain, Application |
| `docs/` | Documentación del proyecto | — |

La app referencia Microsoft.Maui.Controls 10.0.110, CommunityToolkit.Mvvm 8.4.2 y sqlite-net-pcl 1.11.285. Infraestructura referencia EF Core SQL Server 10.0.15. La API registra el esquema JWT Bearer 10.0.15 y el middleware de autenticación y autorización. La configuración de autenticación utiliza valores del entorno de ejecución. Guarda cualquier secreto de desarrollo en User Secrets o en variables de entorno.

## Compilación local

Usa el SDK de .NET 10 y los workloads de MAUI para Android y Windows. Para Android instala el SDK de Android y un JDK compatibles con el workload. La restauración requiere acceso a NuGet o una caché completa.

Ejecuta estos comandos por separado desde la raíz. El objetivo Compile de Android compila el código sin empaquetarlo ni firmarlo.

```powershell
dotnet build app/MarcaSegura.Mobile/MarcaSegura.Mobile.csproj -f net10.0-windows10.0.19041.0 -p:TargetFrameworks=net10.0-windows10.0.19041.0
dotnet build app/MarcaSegura.Mobile/MarcaSegura.Mobile.csproj -f net10.0-android -p:TargetFrameworks=net10.0-android -t:Compile
dotnet build api/Asistencia.slnx
```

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

