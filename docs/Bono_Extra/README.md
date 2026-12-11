# Bono extra UCENM · NovaCapital Premium 1.1.0

## Cartografía de la candidata 1.1.0 · versionCode 7

**Asistencia → Mapa y geocerca** usa Microsoft.Maui.Controls.Maps 10.0.110 en Android con Google Play Services operativo y una clave Maps SDK válida. El botón **Usar OpenStreetMap** permite cambiar de proveedor si Google no dibuja el mapa. Huawei GLA-LX3 no tiene instalados Google Play Services ni Play Store. En ese teléfono y en Windows, Mapsui 5.2.0 presenta OpenStreetMap de forma interactiva. El esquema existente se usa sin Internet o si el renderizador falla.

El sitio, el radio y la ubicación proceden del perfil y del lector GPS existente. La posición del empleado, el radio y la geocerca se dibujan localmente sin enviar coordenadas exactas al proveedor. El proveedor recibe los identificadores de los mosaicos necesarios para la vista. El círculo usa el radio configurado en metros y el mapa ajusta el encuadre para el sitio y el empleado. La validación del servidor sigue aplicando las reglas de asistencia.

OpenStreetMap usa HTTPS, atribución visible con enlace, un User-Agent del proyecto y una caché local de siete días. Se solicitan solo mosaicos visibles. Sin Internet se muestra el esquema, sin descarga de áreas para uso offline. Este proveedor comunitario se usa para la defensa académica y no ofrece SLA. [Política de mosaicos de OpenStreetMap](https://operations.osmfoundation.org/policies/tiles/)

Para comprobar el APK en el Huawei con el backend local activo, conserva el túnel USB 7297 y habilita Internet para solicitar mosaicos. Abre **Mapa y geocerca**, haz zoom y desplaza el mapa, pulsa **Actualizar GPS** y confirma que se muestran el sitio, el marcador verde del empleado, el círculo, la distancia, la precisión y el estado dentro o fuera de zona. Activa temporalmente el modo avión con Wi-Fi apagado para comprobar que aparece el esquema. Para la validación literal con Google Maps, repite el recorrido en un Android con Google Play Services y compila con `MarcaSeguraMapsKey` fuera de Git. [Mapa de .NET MAUI](https://learn.microsoft.com/en-us/dotnet/maui/user-interface/controls/map?view=net-maui-10.0) [Mapsui 5](https://mapsui.com/v5/)

## Mapa y biometría

En **Asistencia → Mapa y geocerca** se representa el sitio, su radio y el GPS actual. La app reutiliza la lectura validada de Android y mantiene la decisión de negocio en el servidor. Consulta la sección de cartografía para distinguir los proveedores y el esquema sin conexión.

Configura la clave de Maps SDK for Android en la variable de entorno de la sesión de compilación `MarcaSeguraMapsKey`. Restringe la clave a Maps SDK for Android, al paquete `com.marcasegura.mobile.demo` y a la huella SHA-1 del certificado de firma autorizado. El SDK lee la clave del manifiesto del APK, de modo que la restricción por aplicación es necesaria. No publiques el manifiesto compilado con la clave ni guardes sus valores en Git.

Android solicita biometría fuerte del sistema antes de escribir SQLite. Un fallo, cancelación, bloqueo o ausencia de huella mantiene el formulario y su foto en memoria. No hay PIN de respaldo para el flujo de huella. Windows conserva su comportamiento anterior.

## CSV

En el reporte de supervisor, consulta el periodo y pulsa **Exportar CSV**. La API entrega el detalle diario por empleado con el corte horario de Honduras. El CSV incluye fecha, entradas, salidas, horas, tardanzas y fuera de zona. Se genera con BOM UTF-8 y neutralización de fórmulas en nombres. En Excel, si la configuración regional no separa las columnas automáticamente, importa el archivo indicando UTF-8 y coma. El selector del sistema permite elegir los destinos instalados. Exportar requiere la API 1.1.0 y una sesión activa de supervisor.

## Preparación Azure y separación de entornos

- Defensa local conserva el catálogo y certificados existentes. Compila Demo Android con `MarcaSeguraDemoCa` y usa ADB Reverse 7297. Windows Debug acepta la CA pública local con `MarcaSeguraWindowsPreviewCa`.
- Cloud usa un App Service Linux .NET 10, HTTPS obligatorio, TLS 1.2 o superior y la base sintética Azure SQL. Revisa disponibilidad de **F1** y de Azure SQL gratuito con **AutoPause** al agotar la cuota antes de crear recursos. Confirma región, elegibilidad y la cuota en la suscripción. F1 tiene límites propios de CPU, almacenamiento y disponibilidad. Con SQL gratuito se incluyen hasta 100 000 vCore-segundos y 32 GB por mes por base elegible. No se provisionaron servicios desde esta intervención.
- En Azure SQL, usa administración Entra. Crea una identidad administrada de App Service y un usuario de base para ella con los permisos de lectura y escritura de la aplicación. Usa una identidad independiente con privilegios de migración y semilla para el alta inicial. Limita las reglas SQL a los orígenes autorizados. Evita la opción de acceso global desde servicios Azure.
- Configura `ASPNETCORE_ENVIRONMENT=Production`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__SigningKey` y `ConnectionStrings__Asistencia` en App Service. Genera el JWT con 32 bytes aleatorios codificados en Base64 y almacénalo en el entorno protegido o Key Vault. Usa un emisor diferente del local. Con identidad administrada, la cadena usa `Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False`. Conserva el certificado de plataforma y la validación TLS.
- Desde una consola de operador con la cadena sintética y el JWT configurados solo en el proceso, ejecuta `dotnet Asistencia.Api.dll --migrate` y luego `dotnet Asistencia.Api.dll --seed-demo`. La semilla exige `ASPNETCORE_ENVIRONMENT=Development` solo en el proceso de operador y su contraseña se suministra localmente como `Demo__Password`. En App Service se mantiene Production. Evita ejecutar estos comandos sobre bases existentes con datos reales.
- Usa el ZIP publicado de la API y `Publicar-Azure.ps1` para comprobar que el destino existente cumple los límites y la configuración. El modo predeterminado solo inspecciona. La opción `-Deploy` publica a un destino autorizado. El desafío HTTPS 401 sin credenciales verifica la ruta protegida, y la aceptación requiere iniciar sesión, comprobar persistencia SQL y ejecutar los flujos Android sin USB.
- Android Cloud Demo usa `-p:MarcaSeguraCloudDemo=true -p:MarcaSeguraApiUrl=https://<endpoint>`. Conserva el identificador Demo y firma propia, emplea la confianza TLS del sistema y separa la sesión y SQLite por endpoint. Para alternar APK instalados bajo el mismo identificador, usa incrementos en `versionCode` y firma compatible. Conserva la copia local como contingencia.

## Evidencia

El material publicable se ubicará en [Evidencias_Bono_Extra](../Evidencias_Bono_Extra/). Evita fotografiar participantes, publicar coordenadas o exponer credenciales durante las capturas. Un registro de prueba solo debe guardarse en un catálogo sintético autorizado.

Referencias: [Map de .NET MAUI](https://learn.microsoft.com/en-us/dotnet/maui/user-interface/controls/map?view=net-maui-10.0), [Android BiometricPrompt](https://developer.android.com/reference/android/hardware/biometrics/BiometricPrompt), [Azure App Service](https://learn.microsoft.com/en-us/azure/app-service-web/web-sites-dotnet-get-started), [Azure SQL gratuito](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-tier?view=azuresql-db) y [SQL con identidad administrada](https://learn.microsoft.com/en-us/visualstudio/azure/azure-sql-database-add-connected-service).
