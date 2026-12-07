# Instalación y plan de pruebas — NEXUS v1.0.0-rc.1

Esta guía prepara una computadora Windows x64 para evaluar NEXUS. La aplicación de escritorio necesita Windows y una conexión a SQL Server; no funciona como cliente offline.

## 1. Preparar SQL Server

El esquema requiere SQL Server 2016 o posterior porque valida JSON con ISJSON; utiliza una versión que siga recibiendo soporte para QA. Se puede usar una instancia local Express para una prueba en una sola computadora o una instancia compartida en la LAN/VPN para varios equipos. No expongas el puerto SQL a Internet.

1. Instala/inicia SQL Server Database Engine en el equipo servidor. SSMS o sqlcmd son herramientas administrativas; NEXUS no las necesita en los PCs cliente.
2. Abre sql/001_create_database.sql en SSMS y ejecútalo con una cuenta administradora. Para una base heredada, revisa y ejecuta sql/003_explorer_account_progress.sql. Usa sql/002_verify_database.sql para confirmar catálogos y tablas.
3. Crea un login de Windows para cada evaluador o un grupo de Windows de QA. En la base NEXUS crea su usuario y otorga roles de lectura y escritura de datos. No le des sysadmin ni permisos de administrador de servidor. La instalación del esquema debe realizarla el administrador antes de arrancar la aplicación.
4. Para varios equipos, habilita TCP/IP en SQL Server Configuration Manager, fija un puerto conocido y limita el firewall de entrada a la subred de pruebas o VPN. Confirma nombre DNS, puerto y certificado TLS con el administrador de red.
5. Prueba la identidad del evaluador contra la base desde el PC cliente usando una herramienta SQL aprobada antes de abrir el juego. Debe poder consultar y modificar datos en NEXUS.

## 2. Descargar y ejecutar

1. Descarga el asset NEXUS-v1.0.0-rc.1-win-x64.zip en la [página de la Release RC1](https://github.com/magrand0250/NEXUS-/releases/tag/v1.0.0-rc.1).
2. Extrae todos los archivos a una carpeta local. No separes NEXUS.windowsforms.exe de Assets.
3. Si el servidor no es la instancia local .\SQLEXPRESS, configura NEXUS_SQLSERVER antes del proceso. Ejemplo de autenticación integrada en un dominio:

~~~powershell
$env:NEXUS_SQLSERVER = 'Server=qa-sql.example.net,1433;Database=NEXUS;Integrated Security=True;Encrypt=True;TrustServerCertificate=False'
Start-Process .\NEXUS.windowsforms.exe
~~~

Para el inicio desde Explorador de archivos, registra la misma variable en la sección de variables de entorno del usuario y vuelve a iniciar sesión. No incluyas usuario/contraseña en scripts, archivos versionados o accesos directos. Usa autenticación Windows cuando la infraestructura lo permita. En desarrollo local, el valor predeterminado usa .\SQLEXPRESS con un certificado de confianza local; no uses TrustServerCertificate=True para un servidor compartido.

El ZIP de RC1 se publica autocontenido para win-x64: el equipo no necesita instalar .NET. SQL Server, acceso a la red y permiso de base de datos siguen siendo requisitos.

## 3. Datos de prueba

No se instala un usuario ni contraseña fija. En el primer inicio, crea un perfil sintético, por ejemplo “QA RC1 - Equipo 01”, desde la pantalla de nueva partida. Cada evaluador debe usar un nombre diferente y no ingresar datos personales reales.

La prueba automatizada de integración genera por sí misma un nombre temporal y elimina la partida y el perfil al terminar. No hace falta precargar partidas manualmente ni introducir SQL de datos de prueba.

## 4. Prueba rápida de aceptación

Registrar resultado, Windows, versión de SQL Server, topología (local/LAN), identidad usada (sin anotar credenciales) y pasos para reproducir cualquier defecto.

| ID | Pasos | Resultado esperado |
|---|---|---|
| QA-01 | Iniciar NEXUS, recorrer menú, selección de sector, perfil y ajustes; cerrar ajustes. | Las pantallas cargan, los controles responden y se vuelve al menú sin excepción. |
| QA-02 | Iniciar partida, mover con WASD en horizontal/diagonal y acercarse a paredes. | Movimiento normalizado, colisión y animación responden; la energía disminuye al recorrer distancia. |
| QA-03 | Probar el ataque del Acechador y apartarse durante la señal visual. | Se ve la carga/apuntado antes del rayo; el impacto y daño solo ocurren si el jugador sigue dentro del área objetivo. |
| QA-04 | Recoger arma, moneda y llave; pausar/reanudar y cambiar sector cuando corresponda. | HUD, inventario y controles reflejan el estado de juego. |
| QA-05 | Cerrar una misión guardada, reiniciar NEXUS y elegir Continuar. | Se restablecen perfil, ubicación, salud/energía, recursos, enemigos, botín y estado del ataque. |
| QA-06 | Eliminar una ranura de prueba desde el gestor y actualizar la lista. | La ranura desaparece; no se borra el progreso de cuenta compartido del explorador. |
| QA-07 | Cerrar el acceso a SQL o usar una conexión inválida e intentar guardar. | La aplicación informa que falló el guardado; no lo presenta como exitoso y permite reintentar o cerrar sin guardar. |
| QA-08 | Ejecutar con SQL Server en otro equipo de la LAN usando TLS/cuenta de QA. | El cliente conecta solo desde la red permitida y las operaciones de persistencia terminan correctamente. |

Las expectativas son el plan de prueba; no representan resultados que ya se hayan observado. Completa la columna de resultado en el informe QA tras ejecutar cada caso.

## 5. Validaciones desde código fuente

Requiere Windows, SDK de .NET 10 (y .NET 8 para compilar también la consola):

~~~powershell
dotnet build .\nexus_v2.slnx --configuration Release
dotnet run --project .\NEXUS.windowsforms.Tests\NEXUS.windowsforms.Tests.csproj --configuration Release
~~~

La prueba SQL opcional necesita NEXUS_SQLSERVER configurada, base instalada y permisos de datos:

~~~powershell
$env:NEXUS_ENABLE_SQL_INTEGRATION = '1'
dotnet run --project .\NEXUS.windowsforms.Tests\NEXUS.windowsforms.Tests.csproj --configuration Release
Remove-Item Env:NEXUS_ENABLE_SQL_INTEGRATION
~~~

El test usa una fila de partida temporal. No lo ejecutes contra producción.

## 6. Solución de problemas

- **No se puede conectar / error SSPI:** confirma la cuenta efectiva del proceso, login de Windows en SQL Server, DNS, puerto, TCP/IP, firewall y pertenencia al dominio. Un servicio SQL iniciado por sí solo no prueba acceso a NEXUS.
- **Error de certificado TLS:** instala/confía el certificado correcto y mantén Encrypt=True; no desactives la validación para resolver una conexión de producción.
- **Falta base o tabla:** que el administrador ejecute los scripts SQL. El cliente no sustituye la instalación del esquema.
- **No se encuentra un recurso visual:** vuelve a extraer el ZIP completo para conservar la carpeta Assets junto al ejecutable.
- **No abre en un equipo ARM/32 bits:** este asset RC1 se publica para Windows x64.
- **No puede guardarse al cerrar:** el juego presenta el error SQL y pregunta si se debe reintentar o cerrar sin los cambios recientes.

## 7. Instalador conectado a GitHub

La RC1 usa el ZIP de GitHub Releases. Es compatible con equipos Windows x64 y no requiere SDK/runtime, y permite revisar/extraer los archivos sin privilegios de administrador. Un instalador MSI/MSIX o un descargador que siempre consulte “latest” es viable, pero no se incluye en esta RC: requeriría resolver identidad/firma de publicador, actualización, validación del paquete, permisos y soporte de desinstalación. Sin certificado de firma ni pruebas de actualización, el ZIP es la ruta de instalación verificable para QA.
