# NEXUS — Release Candidate 1

NEXUS es un videojuego de exploración y combate de ciencia ficción para Windows. La versión gráfica combina una partida 2D en tiempo real con perfiles de explorador y guardado persistente en SQL Server.

Esta publicación es una versión candidata para pruebas externas, no una declaración de versión final.

## Funcionalidades

- Menú Windows Forms, selección de sector, perfil del explorador y configuración.
- Movimiento, colisiones, salud, energía, armas, enemigos, botín y objetivos de misión.
- Enemigos Acechador con ataque láser telegráfico y animación de marcha.
- Pausa, reintento, cierre de misión y transición entre sectores.
- Gestor de ranuras para crear, listar, continuar y eliminar partidas.
- Guardado transaccional en SQL Server; el estado de juego se almacena como instantánea JSON junto con proyecciones relacionales.
- Aplicación de consola Hito 3 separada, dirigida a .NET 8.

## Tecnologías

- C# y .NET 10 para el cliente Windows Forms.
- Microsoft.Data.SqlClient para acceso directo desde el cliente a SQL Server.
- SQL Server Database Engine y scripts T-SQL en la carpeta sql.
- .NET 8 para el ejecutable de consola heredado.
- GitHub Actions para compilar, validar y generar el paquete Windows.

## Descargar y ejecutar la RC

Descarga NEXUS-v1.0.0-rc.1-win-x64.zip desde la [Release v1.0.0-rc.1](https://github.com/magrand0250/NEXUS-/releases/tag/v1.0.0-rc.1), extrae todo el archivo y ejecuta NEXUS.windowsforms.exe. Conserva junto al ejecutable la carpeta Assets incluida en el ZIP.

El paquete Windows x64 es autocontenido y no requiere instalar el SDK ni el runtime de .NET. La aplicación sí necesita una base NEXUS de SQL Server accesible. Consulta la [guía de instalación y pruebas QA](docs/INSTRUCCIONES_INSTALACION_RC1.md).

## Requisitos

- Windows 10/11 de 64 bits.
- Instancia accesible de SQL Server 2016 o posterior (el esquema usa ISJSON; para QA elige una versión que siga recibiendo soporte). Para una instalación nueva, prepara la base con sql/001_create_database.sql.
- Red local/VPN hasta el servidor si no se usa la instancia local SQLEXPRESS.
- Para compilar desde código: SDK de .NET 10 y herramientas de escritorio de Windows Forms. El proyecto de consola requiere .NET 8.

## SQL Server y red

Sin configuración adicional, el cliente intenta usar .\\SQLEXPRESS con autenticación integrada y configuración local de desarrollo. Para apuntar a otra instancia, define NEXUS_SQLSERVER en el entorno del proceso antes de iniciar la aplicación. Ejemplo de autenticación integrada en una red administrada:

~~~powershell
$env:NEXUS_SQLSERVER = 'Server=qa-sql.example.net,1433;Database=NEXUS;Integrated Security=True;Encrypt=True;TrustServerCertificate=False'
~~~

Sustituye el host por el nombre real y usa un certificado TLS que los equipos cliente puedan validar. La conexión es directa del cliente WinForms a SQL Server; no hay API/web server. Habilita TCP/IP y permite el puerto SQL únicamente desde la subred/VPN de QA. No expongas SQL Server en Internet. No guardes credenciales en el repositorio, scripts, logs ni el ZIP. ISJSON está disponible desde SQL Server 2016; la versión del motor del entorno de revisión no se pudo confirmar. Consulta la [documentación de ISJSON de Microsoft](https://learn.microsoft.com/en-us/sql/t-sql/functions/isjson-transact-sql?view=sql-server-ver17).

Para la base:

1. Una cuenta administradora ejecuta sql/001_create_database.sql en una instancia nueva.
2. Para bases heredadas, revisar sql/003_explorer_account_progress.sql; comprobar el estado con sql/002_verify_database.sql.
3. Conceder a la identidad de la aplicación solo acceso de lectura/escritura a NEXUS. No necesita permisos de administrador si el esquema está instalado.

## Compilar y validar

Desde PowerShell en la raíz:

~~~powershell
dotnet build .\nexus_v2.slnx --configuration Release
dotnet run --project .\NEXUS.windowsforms.Tests\NEXUS.windowsforms.Tests.csproj --configuration Release
~~~

Las pruebas predeterminadas validan reglas locales y el manejo de errores de conexión. La prueba de integración SQL es optativa; usa un perfil/partida temporal y trata de borrarlo:

~~~powershell
$env:NEXUS_ENABLE_SQL_INTEGRATION = '1'
dotnet run --project .\NEXUS.windowsforms.Tests\NEXUS.windowsforms.Tests.csproj --configuration Release
Remove-Item Env:NEXUS_ENABLE_SQL_INTEGRATION
~~~

La integración necesita NEXUS_SQLSERVER configurada y una base ya preparada. No uses una base de producción para la prueba.

Para generar localmente el mismo tipo de paquete autocontenido:

~~~powershell
dotnet publish .\NEXUS.windowsforms\NEXUS.windowsforms.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --output .\NEXUS.windowsforms\bin\Release\net10.0-windows\win-x64\publish
~~~

## Guardar y continuar

Inicia NEXUS, crea un perfil y una partida, avanza y recoge un recurso, cierra la misión y vuelve al gestor de partidas para continuarla. La escena se restaura desde la instantánea guardada en SQL Server. La guía QA enumera las comprobaciones y las limitaciones que deben revisarse en la máquina de prueba.

## Limitaciones conocidas de RC1

- La aplicación de escritorio conecta directamente a SQL Server; no hay una capa API ni un modo offline.
- No se pudo validar la integración SQL en el entorno de desarrollo por un error de autenticación SSPI. La prueba no alcanzó las operaciones CRUD; el entorno externo debe repetirla con credenciales y certificado correctos.
- La interacción visual completa debe validarse en Windows por QA. La compilación no sustituye las pruebas manuales de controles, pantallas, audio y progresión.
- La versión entregada es un ZIP portable. No se distribuye un MSI/MSIX firmado ni un actualizador automático.
- Los requisitos de CPU, RAM y almacenamiento del servidor dependen de usuarios simultáneos, retención y SLA; no se han medido con carga real.

## Documentación

- [Instrucciones de instalación y plan QA RC1](docs/INSTRUCCIONES_INSTALACION_RC1.md)
- [Resultados y limitaciones comprobados](docs/RESULTADOS_QA_RC1.md)
- [Engineering Review](ENGINEERING_REVIEW.md)
- [Persistencia SQL Server](docs/sql-server.md)
- [Arquitectura actual](docs/arquitectura-actual.md)

La consola Hito 3 se ejecuta por separado con:

~~~powershell
dotnet run --project .\nexus_v2.csproj
~~~
