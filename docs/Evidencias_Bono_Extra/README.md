# Evidencias del bono extra · Premium 1.1.0

| Evidencia | Resultado |
| --- | --- |
| [01 · Esquema de geocerca en Huawei](01_huawei_esquema_geocerca.png) | Vista de 1.1.0 con el círculo y radio configurado de 100 m inicial. El dispositivo informa que Google Play Services no está disponible. La captura muestra una lectura de ubicación en curso. |
| [02 · CSV sintético en Excel](02_excel_csv_sintetico.png) | Siete columnas y una fila procedente del endpoint diario del catálogo LocalDB aislado. Se usó el codificador CSV de la aplicación y Excel importó UTF-8 con coma. El recorte solo incluye las celdas sintéticas. |
| [03 · Confirmación y precisión GPS](03_huawei_confirmacion_gps.png) | Huawei obtuvo una lectura física de 4 m de precisión fuera de geocerca. Se ocultó la distancia exacta. El botón biométrico espera una selfie; esta captura no acredita el uso del lector. |

| [04 · Login código 7](04_huawei_login_code7.png) | Huawei con la versión instalada 1.1.0, código 7, y la API local disponible. |

| [05 · OpenStreetMap código 7](05_huawei_openstreetmap_code7.png) | Mosaicos reales, marcador del sitio, círculo y atribución. Android informó que la ubicación del teléfono estaba desactivada durante la toma. |

## Validación registrada

- 47 pruebas de API aprobadas, incluidas dos de concurrencia sobre LocalDB desechable.
- 82 pruebas móviles aprobadas, con resultados biométricos de cancelación, rechazo, bloqueo, ausencia y hardware indisponible. Los negativos no abrieron SQLite; la huella real es una verificación aparte.
- 47 comprobaciones HTTP/SQL con datos sintéticos, incluidas migración, semilla y autorización del reporte diario.
- Compilaciones Windows Debug y Android Release; APK 1.1.0 de Demo firmado con la clave propia, instalado por actualización en el Huawei y abierto con la sesión local conservada.
- Quedan pendientes la cartografía nativa en un equipo con Google Play Services y clave, la aceptación física completa de la huella, el selector de compartir y el despliegue cloud con validación por red móvil.