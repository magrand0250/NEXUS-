# NEXUS

NEXUS es un juego de exploración y combate de ciencia ficción para Windows. La solución contiene la simulación de consola Hito 3 en .NET 8 y una aplicación gráfica Windows Forms en .NET 10. La versión gráfica permite iniciar misiones, jugar en escenarios 2D y conservar partidas mediante SQL Server.

## Estado del proyecto

- Menú, selección de sector, misión, perfil del explorador, controles y configuración en Windows Forms.
- Partida en tiempo real con salud, energía, armas, monedas, llave, enemigos, botín y objetivos de misión.
- Gestor de ranuras para crear, listar, continuar y eliminar partidas.
- Guardado transaccional en SQL Server y recuperación de la escena desde una instantánea JSON.
- Esquema relacional y scripts de instalación y verificación en `sql/`.

## Requisitos

- Windows 10 o posterior.
- .NET 10 SDK y carga de trabajo de escritorio para compilar la interfaz.
- SQL Server Database Engine, con una base `NEXUS` preparada con el script SQL del proyecto.
- .NET 8 SDK para ejecutar la simulación de consola Hito 3.

## Preparar SQL Server

1. Abre `sql/001_create_database.sql` en SQL Server Management Studio y ejecútalo con permisos para crear la base.
2. Concede a la cuenta de ejecución permisos `SELECT`, `INSERT`, `UPDATE` y `DELETE` sobre la base `NEXUS`.
3. Para una base `NEXUS` existente que aún no tenga la tabla de progreso de perfil, ejecuta `sql/003_explorer_account_progress.sql`.
4. Comprueba tablas, catálogos y perfiles con `sql/002_verify_database.sql`.

Sin configuración adicional, la aplicación usa la instancia local `SQLEXPRESS` con autenticación integrada. Para otra instancia, define la variable de entorno `NEXUS_SQLSERVER` antes de iniciarla. No guardes contraseñas ni cadenas privadas en Git.

## Compilar y ejecutar

```powershell
dotnet build .\nexus_v2.slnx --configuration Release
dotnet run --project .\NEXUS.windowsforms\NEXUS.windowsforms.csproj
```

Para ejecutar la versión de consola Hito 3:

```powershell
dotnet run --project .\nexus_v2.csproj
```

El juego gráfico guarda la partida al cerrar la misión y al cambiar de sector. Si el guardado falla, muestra el error y permite reintentar o salir sin guardar los últimos cambios.

## Prueba manual de persistencia

1. Inicia NEXUS, crea un perfil y una partida.
2. Muévete y recoge un arma o recurso.
3. Cierra la misión, vuelve a abrir NEXUS y elige la partida para continuar.
4. Comprueba que la ubicación, recursos, monstruos y botín coincidan con el último guardado.
5. Usa `sql/002_verify_database.sql` para consultar el estado almacenado y prueba la eliminación de la ranura.

## Pruebas automatizadas

```powershell
dotnet run --project .\NEXUS.windowsforms.Tests\NEXUS.windowsforms.Tests.csproj --configuration Release
```

El conjunto verifica nombres de perfil, validación de instantáneas y manejo de errores de conexión. La integración opcional de guardar, cargar y eliminar usa una ranura temporal; revisa [las instrucciones de las pruebas](NEXUS.windowsforms.Tests/README.md).

## Documentación

- [Persistencia SQL Server](docs/sql-server.md)
- [Diseño del juego](docs/diseno-del-juego.md)
- [Arquitectura actual](docs/arquitectura-actual.md)
- [Arquitectura propuesta](docs/arquitectura-propuesta.md)
- [Modelo de datos](docs/modelo-de-datos-propuesto.md)
- [Análisis técnico](docs/analisis-tecnico.md)
- [Evidencias y bocetos](docs/evidencias/)
- [Entregas](docs/entregas/)

GitHub Actions compila la aplicación Windows Forms en cada push a `main`, en los pull requests y bajo ejecución manual.

Las etiquetas `v*` activan la publicación de una versión Windows auto-contenida mediante GitHub Releases. SQL Server sigue siendo un requisito externo y se prepara con los scripts anteriores.
