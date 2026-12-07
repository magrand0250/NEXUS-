# Resultados comprobados — NEXUS v1.0.0-rc.1

Este informe distingue ejecuciones efectivas de pruebas pendientes. Completarlo con los resultados del evaluador externo.

## Entorno de esta revisión

- Repositorio: magrand0250/NEXUS-, rama main.
- Sistema: Windows 10 x64.
- SDK local observado: .NET 10.0.402.
- SQL Server Express local: servicio SQLEXPRESS iniciado; la autenticación integrada de este entorno no pudo abrir la conexión.
- La base NEXUS y su versión no pudieron inspeccionarse; no se da por hecho que estén instaladas.

## Resultados

| Prueba | Resultado | Evidencia / alcance |
|---|---|---|
| Build Release de la solución | **PASS**, 0 errores y 10 advertencias. | 6 advertencias CS de nulabilidad en la consola .NET 8; 4 advertencias NU1900 al no poder consultar el índice de vulnerabilidades de NuGet. |
| Validaciones automáticas sin SQL | **PASS**, 8 pruebas; la integración SQL se omitió en esta ejecución predeterminada. | Incluye validación de perfil, manejo de errores de conexión y round-trip JSON del estado del ataque del Acechador. |
| Integración SQL Save/Load/Delete | **FAIL antes de CRUD**: “El nombre principal no es correcto. No se puede generar contexto SSPI.” | No se pudo afirmar que guardar o continuar funcionen en SQL Server. Repetir con credenciales/TLS válidos. |
| Interfaz Windows Forms | **No verificada manualmente.** | El proceso de prueba respondió, pero la herramienta de escritorio no expuso una ventana seleccionable; no se inspeccionaron controles visualmente. Ejecutar QA-01 a QA-07 en el equipo de QA. |
| Prueba desde cliente en LAN | No ejecutada. | Necesita servidor y equipo cliente de QA en la misma red/VPN. |
| Ejecutable autocontenido win-x64 | **PASS**, publish local terminado. | NEXUS.windowsforms.exe (141,355,936 bytes) y Assets presentes bajo bin/Release/net10.0-windows/win-x64/publish. |
| Paquete ZIP local | **PASS**, creado e inspeccionado en bin/Release/net10.0-windows/win-x64/NEXUS-v1.0.0-rc.1-win-x64.zip. | 226,593,162 bytes; 22 entradas, incluido el ejecutable y 20 recursos Assets. Este ZIP de trabajo no se añade al repositorio. |
| Release asset en GitHub | Pendiente. | Se crea al publicar la etiqueta v1.0.0-rc.1 y terminar el workflow de Release. |

## Análisis de CI existente

El commit 453b2c489fe927915df19eaa13dccc5bc8e33d43 recibió un workflow Build de GitHub Actions completado con resultado success. Ese run probó ese commit, no las ediciones RC1 posteriores. El workflow debe volver a pasar para el commit que lleva la etiqueta RC.

## Defectos y límites abiertos

1. La autenticación SSPI impidió conectar desde el entorno de revisión; hace falta una prueba con la identidad y certificado de la infraestructura de QA.
2. La interfaz y el flujo completo del juego requieren las pruebas manuales QA-01–QA-07 en una máquina Windows con ventana interactiva.
3. El camino de red LAN requiere SQL Server remoto con TCP/TLS/firewall configurados y no se probó aquí.
4. No se ha probado restauración de backup, capacidad, latencia ni varios clientes concurrentes.

No se generaron capturas: no se completó una sesión visual ni una conexión SQL satisfactoria que pudiera constituir evidencia real.
