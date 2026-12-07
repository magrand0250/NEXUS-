# JORNADA 01 — ENGINEERING REVIEW

**Proyecto:** NEXUS
**Fecha de revisión:** 7 de diciembre de 2026
**Alcance:** inspección del árbol de trabajo local, código fuente, proyectos, scripts SQL, pruebas y configuración de CI. Los cambios locales preexistentes se conservaron.

## Resumen ejecutivo

NEXUS contiene dos ejecutables distintos: una simulación de consola para .NET 8 en la raíz y una aplicación de escritorio Windows Forms para `net10.0-windows`. La aplicación gráfica implementa el juego 2D y un gestor de partidas con acceso directo a SQL Server a través de `Microsoft.Data.SqlClient`; serializa una instantánea JSON y mantiene proyecciones en tablas relacionales. No se encontró un servicio web/API entre el cliente y SQL Server.

El esquema de instalación define **ocho tablas**. El código contiene caminos de alta/actualización, consulta y borrado para partidas y distintas tablas de apoyo, pero la prueba de integración no pudo autenticarse en SQL Server: Windows devolvió `No se puede generar contexto SSPI`. Por ello, las operaciones CRUD se clasifican como implementadas en código pero no verificadas contra la base real. Tampoco se pudo comprobar la existencia, versión ni contenido actual de la base `NEXUS`.

La solución compiló sin errores y las comprobaciones automatizadas sin base de datos pasaron. Hay advertencias de nulabilidad en el proyecto de consola y una advertencia de NuGet por falta de acceso al índice de vulnerabilidades.

## 1. Revisión del proyecto

### 1.1 Estructura y arquitectura observadas

| Componente | Archivo / ubicación | Función comprobada en el código |
|---|---|---|
| Solución | `nexus_v2.slnx` | Agrupa la aplicación WinForms y el ejecutable de consola. |
| Aplicación de escritorio | `NEXUS.windowsforms/`, `net10.0-windows` | Menú, selección de mapas, perfil, configuración, partida 2D, pausa, audio y gestor de partidas. Inicio en `Program.Main`, que abre `Form1`. |
| Lógica de partida gráfica | `NEXUS.windowsforms/GameForm.cs` | Formulario personalizado que actualiza movimiento, enemigos, recursos, estado de misión y dibujo. El árbol de trabajo contiene una modificación local de este archivo que no forma parte del commit de esta revisión. |
| Persistencia | `NEXUS.windowsforms/Persistence/` | `SqlServerSaveGameRepository` ejecuta SQL; `GameSaveSnapshot` transporta el estado serializable; `SaveGameManagerPanel` presenta y controla ranuras; `ExplorerName` valida el nombre del perfil. |
| Aplicación de consola | `Program.cs`, .NET 8 | Simulación anterior con clases de dominio y flujo de consola. Es un ejecutable separado; no es el punto de entrada de la interfaz gráfica. |
| Base de datos | `sql/001_create_database.sql` | Crea la base `NEXUS`, ocho tablas y catálogos iniciales de zonas y misión. |
| Verificación SQL | `sql/002_verify_database.sql` | Consulta tablas, filas, catálogos y cuentas; no modifica datos. |
| Migración de progreso | `sql/003_explorer_account_progress.sql` | Crea `ExplorerAccount` si falta e importa progreso desde partidas existentes. |
| Pruebas | `NEXUS.windowsforms.Tests/` | Pruebas de validación y fallo de conexión; incluye integración SQL opcional para guardar, cargar y eliminar una partida temporal. |
| CI | `.github/workflows/build.yml`, `.github/workflows/release.yml` | Compila y corre validaciones en Windows; una etiqueta `v*` genera un paquete Windows autocontenido. |

### 1.2 Misiones y funcionalidades existentes

- **Presente en el código:** ciclo de juego 2D, movimiento con teclado, energía, enemigos, botín, armas, salud, selección de zonas y ventanas/paneles de WinForms.
- **Presente en el código:** lista de partidas, creación de perfil/partida, continuación, eliminación y guardado transaccional mediante SQL Server.
- **Presente en el código:** una instantánea JSON guarda el estado detallado de la partida. Las tablas relacionales guardan parte del mismo estado y proyecciones para consulta.
- **Presente por separado:** simulación de consola .NET 8 en `Program.cs`; la interfaz gráfica WinForms no la inicia como su lógica principal.
- **No demostrado durante esta revisión:** navegación visual y controles en ejecución interactiva; esta revisión no inició una sesión de juego de escritorio. La compilación prueba que los proyectos compilan, no que cada pantalla funcione correctamente con un usuario.
- **No demostrado durante esta revisión:** conexión funcional a la base `NEXUS`, estado real de sus tablas, ni restauración de una partida guardada previamente. La integración se detuvo en autenticación SSPI antes de ejecutar sus operaciones.

## 2. MISIÓN 01 — TECHNICAL ASSESSMENT

Los ejemplos siguientes son extractos del código existente en el árbol de trabajo inspeccionado. Las líneas son aproximadas y pueden moverse con cambios posteriores.

### 2.1 Lógica de programación — movimiento y gasto de energía

**Archivo:** `NEXUS.windowsforms/GameForm.cs`, aproximadamente líneas 335–364.

```csharp
var dx = (moveRight ? 1 : 0) - (moveLeft ? 1 : 0);
var dy = (moveDown ? 1 : 0) - (moveUp ? 1 : 0);
if (dx == 0 && dy == 0)
{
    UpdateWalkAnimation(elapsed, false);
    return;
}
var length = MathF.Sqrt(dx * dx + dy * dy);
var speed = energy > 0 ? PlayerSpeedWithEnergy : PlayerSpeedExhausted;
var stepX = dx / length * speed * elapsed;
var stepY = dy / length * speed * elapsed;

if (IsWalkable(playerX + stepX, playerY)) playerX += stepX;
if (IsWalkable(playerX, playerY + stepY)) playerY += stepY;

var distance = MathF.Sqrt(MathF.Pow(playerX - oldX, 2) + MathF.Pow(playerY - oldY, 2));
distanceSinceEnergy += distance;
if (distanceSinceEnergy >= 230 && energy > 0)
{
    distanceSinceEnergy -= 230;
    energy--;
}
```

**Funcionamiento:** calcula dirección, normaliza el desplazamiento para que la diagonal no sea más rápida, reduce la velocidad al agotarse la energía, bloquea el movimiento por eje y consume una unidad de energía por cada 230 unidades recorridas.

**Importancia en NEXUS:** constituye una regla central del juego y vincula controles, colisiones, movimiento y recurso de energía.

### 2.2 Arreglos y colección — cuadrícula del mapa

**Archivo:** `NEXUS.windowsforms/GameForm.cs`, líneas 1659–1666; el formulario también usa colecciones de enemigos, botín y ranuras.

```csharp
float[] columns = [164, 260, 356, 452, 548, 644, 740, 836, 932, 1028, 1124];
float[] rows = [688, 588, 506, 406, 326, 266];
var col = Enumerable.Range(0, columns.Length).MinBy(i => MathF.Abs(playerX - columns[i]));
var rowIndex = Enumerable.Range(0, rows.Length).MinBy(i => MathF.Abs(playerY - rows[i]));
var row = rowIndex + 1;
return $"{row}{(char)('A' + col)}";
```

**Funcionamiento:** guarda coordenadas de columnas y filas en arreglos, busca las posiciones más cercanas al jugador y forma una celda como `1A`.

**Importancia en NEXUS:** permite mostrar una referencia de ubicación discreta para el mapa y evidencia el uso de arreglos, LINQ y colecciones del juego.

### 2.3 Programación orientada a objetos — entidad de monstruo

**Archivo:** `NEXUS.windowsforms/GameForm.cs`, aproximadamente líneas 1676–1688.

```csharp
private sealed class Monster(string name, float x, float y, bool isLarge)
{
    public string Name { get; } = name;
    public float X { get; set; } = x;
    public float Y { get; set; } = y;
    public bool IsLarge { get; } = isLarge;
    public int MaxHealth { get; } = isLarge ? 200 : 100;
    public int Health { get; set; } = isLarge ? 200 : 100;
    public bool Alive { get; set; } = true;
    public float AttackTimer { get; set; }
}
```

**Funcionamiento:** cada instancia encapsula identidad, posición, tamaño, salud, estado vivo y temporizador de ataque. `GameForm` mantiene instancias y actualiza/dibuja cada enemigo.

**Importancia en NEXUS:** representa una entidad de juego con estado y comportamiento asociado. La arquitectura actual todavía mantiene esta clase anidada dentro del formulario; si se amplía el dominio conviene extraerla para separar reglas y presentación.

### 2.4 Windows Forms — eventos de formulario

**Archivo:** `NEXUS.windowsforms/Form1.cs`, aproximadamente líneas 37–53.

```csharp
MouseClick += HandleMenuClick;
MouseMove += HandleMenuMouseMove;
KeyDown += HandleEscape;
KeyPreview = true;
Resize += HandleResize;
Shown += (_, _) =>
{
    GameAudio.Start();
    ShowLoadingScreen();
};
FormClosed += (_, _) =>
{
    ImageAnimator.StopAnimate(animatedMenuBackground, MenuFrameChanged);
    animatedMenuBackground.Dispose();
    mainProfileHud.Dispose();
    GameAudio.Stop();
};
```

**Funcionamiento:** el formulario enlaza eventos de mouse, teclado, tamaño, apertura y cierre con acciones del menú; al abrir inicia audio/carga y al cerrar libera recursos.

**Importancia en NEXUS:** confirma que el menú es una interfaz WinForms basada en eventos. `GameForm` también enlaza `KeyDown`, temporizador y eventos del control del campo de batalla.

### 2.5 Integración C# con SQL Server — guardado parametrizado y transaccional

**Archivo:** `NEXUS.windowsforms/Persistence/SqlServerSaveGameRepository.cs`, aproximadamente líneas 134–161 y 204–227.

```csharp
var json = JsonSerializer.Serialize(snapshot, JsonOptions);
await using var connection = new SqlConnection(connectionString);
await connection.OpenAsync(cancellationToken);
await EnsureAccountTableAsync(connection, cancellationToken);
await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
    IsolationLevel.Serializable, cancellationToken);
try
{
    const string saveSql = """
        IF EXISTS (SELECT 1 FROM dbo.SaveGame WITH (UPDLOCK,HOLDLOCK) WHERE SaveGameId=@id)
            UPDATE dbo.SaveGame SET Name=@name, UpdatedAt=SYSUTCDATETIME(), Health=@health,
                Energy=@energy, Coins=@coins, Kills=@kills, LocationName=@location,
                GameStateJson=@state WHERE SaveGameId=@id;
        ELSE
            INSERT dbo.SaveGame(SaveGameId,Name,CreatedAt,UpdatedAt,SchemaVersion,Health,
                Energy,Coins,Kills,LocationName,GameStateJson)
            VALUES(@id,@name,SYSUTCDATETIME(),SYSUTCDATETIME(),1,@health,@energy,@coins,
                @kills,@location,@state);
        """;
    await using var command = new SqlCommand(saveSql, connection, transaction);
    AddSnapshotParameters(command, snapshot, json);
    await command.ExecuteNonQueryAsync(cancellationToken);
    // El mismo método actualiza las tablas de proyección y confirma la transacción.
    await transaction.CommitAsync(cancellationToken);
}
catch
{
    await transaction.RollbackAsync(CancellationToken.None);
    throw;
}
```

**Funcionamiento:** abre `SqlConnection`, serializa el estado, inserta o actualiza `SaveGame`, vincula valores mediante parámetros tipados, agrupa las escrituras relacionadas en una transacción serializable y revierte ante excepción. El método completo actualiza también `Explorer`, `MissionProgress`, `ZoneProgress`, `InventoryItem` y `ExplorerAccount`.

**Importancia en NEXUS:** conecta el ciclo de vida de la partida gráfica con SQL Server y evita concatenar datos del jugador en las sentencias. La cadena se obtiene de configuración externa; no se incluye una credencial en este informe.

### 2.6 Elementos pendientes o no encontrados

- No se observó una API o servicio de aplicación entre la interfaz WinForms y SQL Server: el proceso de escritorio conecta directamente a la base.
- No se verificó en runtime el conjunto completo de pantallas ni una sesión de juego visual.
- La prueba de guardado/carga/eliminación existe, pero su ejecución real no pasó por un problema de autenticación; ver Misión 02.

## 3. MISIÓN 02 — DATABASE ASSESSMENT

### 3.1 Inventario del esquema definido en el repositorio

El script `sql/001_create_database.sql` declara ocho tablas. Este inventario describe el esquema del script, no afirma que todas existan actualmente en una instancia que no pudo consultarse.

| Tabla | Rol observado | Relación / restricciones destacadas |
|---|---|---|
| `Zone` | Catálogo de zonas. | `ZoneId` PK, `Code` único; contiene cuatro filas de catálogo insertadas si está vacío. |
| `Mission` | Catálogo de misiones. | `MissionId` PK, `Code` único; inserta `mision-iris` si no existe. |
| `SaveGame` | Registro principal de ranura y JSON completo. | PK GUID; límites de salud/energía/contadores; `GameStateJson` debe satisfacer `ISJSON`. |
| `ExplorerAccount` | Progreso acumulado por nombre de explorador. | Nombre como PK; checks no negativos. También se crea/importa mediante la migración 003 o desde el repositorio si falta. |
| `Explorer` | Proyección relacional del jugador de una ranura. | Relación única a `SaveGame`, borrado en cascada; salud/energía acotadas. |
| `MissionProgress` | Estado relacional de misión de una ranura. | PK/FK de partida, FK a `Mission`, borrado en cascada desde partida. |
| `InventoryItem` | Proyección de artículos, arma, llave y monedas. | FK con cascada; clave única por partida y código; cantidad positiva. |
| `ZoneProgress` | Zona y coordenadas guardadas por partida. | PK compuesta por partida/zona; FK a ambas; borrado en cascada desde partida. |

La aplicación recupera el estado jugable desde `SaveGame.GameStateJson`. El repositorio escribe proyecciones en las tablas `Explorer`, `MissionProgress`, `InventoryItem` y `ZoneProgress`; no se encontró lectura de esas proyecciones para reconstruir la partida.

### 3.2 Matriz CRUD verificada contra el código

**Clave de lectura:** “En código” describe sentencias/rutas observadas, no una operación confirmada en la base. La prueba SQL no se autenticó, así que ninguna fila de la matriz se marca como probada con éxito.

| Tabla | Create | Read | Update | Delete | Evidencia / estado de runtime |
|---|---|---|---|---|---|
| `Zone` | Semillas en `001_create_database.sql` | No hay lectura de catálogo observada en el cliente | No hay edición de catálogo | No es operación normal del juego | Definición/seed presente; estado real no consultado. |
| `Mission` | Semilla en `001_create_database.sql` | El cliente no consulta el catálogo para continuar | No hay edición de catálogo | No es operación normal del juego | Definición/seed presente; estado real no consultado. |
| `SaveGame` | `SaveAsync` inserta si el GUID no existe | `ListAsync` y `LoadAsync` | `SaveAsync` actualiza si el GUID existe | `DeleteAsync`; FKs dependientes borran en cascada | CRUD implementado en código. La integración no pudo abrir conexión; ningún CRUD confirmado contra SQL Server. |
| `ExplorerAccount` | `GetAccountProgressAsync` importa/crea; `SaveAsync` inserta si no existe | `GetAccountProgressAsync`/`ReadAccountProgressAsync` | `SaveAsync` actualiza el progreso | No hay borrado de cuenta en el flujo de usuario; la prueba intenta limpiar su perfil temporal | C/R/U presentes. D no definido para usuarios y puede ser innecesario sin política de borrado de perfil. Runtime SQL no verificado. |
| `Explorer` | `SaveAsync` usa `MERGE` con rama de inserción | No hay lectura directa observada | `MERGE` actualiza datos del explorador | Borrado en cascada al eliminar `SaveGame` | C/U en código; R independiente no implementado; D por cascada previsto en el esquema. Runtime no verificado. |
| `MissionProgress` | `SaveAsync` usa `MERGE` | No hay lectura directa observada | `MERGE` actualiza estado | Borrado en cascada al eliminar `SaveGame` | C/U en código; R independiente no implementado; D por cascada previsto. Runtime no verificado. |
| `InventoryItem` | `SaveAsync` vuelve a insertar arma/llave/monedas | No hay lectura directa observada | Se implementa como reemplazo: borra artículos de la ranura y los inserta de nuevo | Borrado durante reemplazo y en cascada al eliminar `SaveGame` | Escritura de reemplazo en código; lectura no implementada; runtime no verificado. |
| `ZoneProgress` | `SaveAsync` usa `MERGE` | No hay lectura directa observada | `MERGE` actualiza zona/coordenadas | Borrado en cascada al eliminar `SaveGame` | C/U en código; R independiente no implementado; D por cascada previsto. Runtime no verificado. |

**Lectura CRUD:** para catálogos, modificar filas desde scripts de administración y no desde el cliente es razonable en el alcance observado. Para tablas de proyección, falta decidir si son solo auditoría/consulta externa o si deberían participar en la carga; el juego actual usa el JSON. La eliminación separada de elementos de inventario no está implementada como acción persistente aislada: el guardado reemplaza el conjunto proyectado.

### 3.3 Prueba de guardar y continuar

El proyecto incluye en `NEXUS.windowsforms.Tests/Program.cs` una comprobación de integración optativa que crea una ranura temporal, la guarda, la vuelve a cargar, compara el estado, elimina la ranura y limpia el perfil de prueba.

| Comprobación | Resultado observado |
|---|---|
| `dotnet build .\nexus_v2.slnx --configuration Release` | **PASS**. Los tres proyectos compilaron con 0 errores. 8 advertencias: 6 de nulabilidad en `Program.cs` de consola y 2 NU1900 por no poder consultar `https://api.nuget.org/v3/index.json`. |
| Pruebas predeterminadas de `NEXUS.windowsforms.Tests` | **PASS**, 7 comprobaciones: nombre vacío/recortado y límites de 80/81 caracteres; validación previa a SQL; el error de conexión no se presenta como guardado exitoso. La integración SQL aparece como omitida en esa ejecución. |
| Integración SQL con `NEXUS_ENABLE_SQL_INTEGRATION=1` | **FAIL antes de CRUD**: `El nombre principal no es correcto. No se puede generar contexto SSPI.` El mismo error se obtuvo con el valor de conexión documentado para `SQLEXPRESS`. No se pudo guardar, cargar ni continuar una partida. |
| Estado del servicio | El servicio local `MSSQL$SQLEXPRESS` aparece iniciado y existe `sqlcmd`; esto no acredita autenticación ni que `NEXUS` esté creada. Una consulta local de solo lectura tampoco pudo conectar por problemas de credenciales/cifrado del cliente. |

**Conclusión de prueba:** guardar y continuar están implementados, pero **no se verificaron como funcionales** en esta ejecución. Para completar una prueba válida se necesita una sesión Windows con credenciales aceptadas por SQL Server (o un secreto SQL válido), certificado/TLS que el cliente pueda validar y una base `NEXUS` inicializada. Después debe repetirse la integración temporal y comprobar también las filas con `sql/002_verify_database.sql`.

### 3.4 Mejoras pendientes de base de datos

1. **Resolver autenticación y conectividad de entorno** y ejecutar la integración; actualmente impide confirmar incluso la apertura de conexión.
2. **Versionar migraciones de forma explícita.** `SaveGame.SchemaVersion` se escribe como `1`, pero no se observó un flujo de migración de instantáneas/versiones al cargar.
3. **Evitar depender de valores `IDENTITY` asumidos.** `AddSnapshotParameters` asigna IDs de zona 1–4 desde nombres; `MissionProgress` usa misión predeterminada `1`. Un catálogo con distinto orden puede apuntar a una fila equivocada o fallar. Resolver por `Code` y verificar catálogos/semillas.
4. **Definir la fuente canónica del estado.** Se guarda JSON completo además de proyecciones relacionales; actualmente la carga consume el JSON. Documentar o retirar las proyecciones que no tengan consumidor y probar consistencia entre ambas representaciones.
5. **Revisar permisos/DDL de cuenta.** `EnsureAccountTableAsync` intenta crear `ExplorerAccount` al conectar si falta. En producción es preferible aplicar migraciones con administrador y conceder a la cuenta de aplicación solo los permisos requeridos; el script 003 permite preparar una base heredada.
6. **Añadir una ruta de lectura/recuperación y retención** si se necesitan informes/auditoría de inventario y zonas, junto con índices medidos para ordenar ranuras por `UpdatedAt` y buscar cuentas.
7. **Completar validación del JSON** y estrategia de recuperación ante una versión desconocida o una instantánea corrupta; `ISJSON` confirma sintaxis JSON, no invariantes de dominio.
8. **Definir retención y eliminación de perfiles.** El progreso de cuenta no se elimina al borrar partidas; esto preserva progreso, pero hace falta una política de privacidad/retención si se incorporan usuarios reales.
9. **Plan operativo:** backups, restauración ensayada, actualizaciones de motor, TLS confiable y monitorización de fallos de conexión/transacción.

## 4. MISIÓN 03 — INFRASTRUCTURE REQUEST

### 4.1 Arquitectura que debe soportar

El cliente es una aplicación de escritorio Windows Forms que se instala/ejecuta en cada PC y se conecta directamente a SQL Server usando `Microsoft.Data.SqlClient`. No se encontró servidor web, API, Linux, contenedores ni motor de juego externo; no se solicitan. Los equipos cliente no necesitan instalar SQL Server.

### 4.2 Solicitud preliminar para una primera instalación compartida

| Componente | Solicitud inicial | Motivo / condición |
|---|---|---|
| Sistema operativo | Windows Server 2025 Standard x64 | Compatible con SQL Server 2025; Windows administra servicio, actualizaciones, firewall, autenticación integrada y certificados. Windows Server 2022 también es alternativa compatible si ya está estandarizado. |
| Motor | SQL Server 2025 Standard, Database Engine Services, último CU aprobado | El esquema usa T-SQL, `ISJSON` y `Microsoft.Data.SqlClient`; SQL Server 2025 es una versión compatible actual y Windows Server 2025 figura como plataforma admitida. Standard para instancia central compartida con margen operativo; Express solo para piloto pequeño. |
| CPU | 4 vCPU | Estimación inicial para pocas decenas de usuarios concurrentes y este esquema pequeño; no se midió concurrencia real. SQL Server Express está limitado a cuatro cores si se elige para un piloto. |
| Memoria | 16 GB RAM | Reserva para sistema operativo, SQL Server, caché y crecimiento moderado; estimación de arranque, no cálculo de carga observada. Para Express el motor está limitado a 1,410 MB de buffer pool, por lo que asignarle mucha RAM no elimina ese tope. |
| Almacenamiento | 200 GB SSD/NVMe, ampliable; separar sistema y datos/log/backups si la plataforma lo permite | El estado de juego hoy es pequeño, pero no hay datos de número de usuarios, frecuencia de guardado, retención o plazo de backup para dimensionar con precisión. Espacio facilita logs y copias; ajustar luego con telemetría. |
| Herramientas de administración | SSMS actual o `sqlcmd`; no requieren estar en el servidor de producción | Para aplicar `sql/001`/`003`, ejecutar `sql/002` y administrar el motor. No son dependencia del cliente de juego. |
| Aplicación cliente | Paquete Windows x64 autocontenido definido por `release.yml`; alternativamente .NET 10 Desktop Runtime si se distribuye dependiente | El workflow actual publica `win-x64` autocontenido y single-file, de modo que el PC cliente no requiere instalar el runtime .NET. El servidor SQL no aloja el ejecutable del juego. |

La estimación de cómputo es un **perfil piloto**, no capacidad garantizada. Para pocas cuentas de prueba sin requisitos de alta disponibilidad puede usarse SQL Server 2025 Express en el mismo servidor Windows, sabiendo que Express limita la base relacional a 50 GB, el motor a 4 cores y el buffer pool a 1,410 MB. Si se requiere soporte, más capacidad o continuidad de servicio, usar Standard y dimensionar/licenciar según usuarios, concurrencia y SLA. La edición y costos deben aprobarse por el responsable de licencias.

### 4.3 Red, conexiones y seguridad

1. Permitir acceso únicamente desde las subredes de los PCs NEXUS mediante TCP al puerto SQL configurado (preferir puerto estático y una regla de firewall acotada); no publicar SQL Server directamente en Internet. Si los usuarios son remotos, entrar por VPN/red privada.
2. La aplicación recibe su conexión de `NEXUS_SQLSERVER`; el código también contempla `SQLEXPRESS` local por defecto. Para el servidor, configurar el nombre DNS/instancia, base `NEXUS`, TLS con certificado confiable y autenticación integrada si PCs/servidor están en el mismo dominio. Usar una identidad de servicio/cuenta de mínimo privilegio; si se decide autenticación SQL, custodiar el secreto en un almacén del sistema, nunca en Git ni en el ejecutable.
3. Ejecutar una vez el script SQL de creación/migración con el administrador. Conceder al usuario de aplicación acceso solamente a la base y permisos necesarios de lectura/escritura; evitar `sysadmin` y derechos amplios de DDL en runtime. La creación de `ExplorerAccount` durante conexión debe resolverse antes mediante migración o limitarse a una identidad de despliegue.
4. Programar backup completo y de log según el RPO/RTO acordado y probar restauración en una instancia aparte. El repositorio no contiene una política de backup configurada.

### 4.4 Justificación y datos por confirmar

La propuesta conserva el stack Windows Forms + C#/.NET + `Microsoft.Data.SqlClient` + SQL Server que ya existe. SQL Server 2025 requiere Windows Server 2019 o posterior y .NET Framework 4.7.2 para su instalador; la aplicación de escritorio apunta a .NET 10. La documentación de Microsoft confirma compatibilidad de SQL Server 2025 con Windows Server 2025 y 2022, así como requisitos mínimos de hardware muy inferiores a la reserva propuesta. Los 4 vCPU/16 GB/200 GB son una estimación prudente para un piloto compartido, que debe recalibrarse con:

- número de PC/usuarios simultáneos y frecuencia de guardado;
- tamaño y retención esperada de partidas/logs;
- requisitos de disponibilidad, ventanas de mantenimiento, RPO/RTO;
- ubicación de servidor (LAN, nube o centro de datos), dominio/identidad y TLS;
- edición/licenciamiento y plan de soporte.

## 5. Evidencia y alcance de verificación

- Evidencia reproducible de compilación y pruebas: comandos y resultados consignados en §3.3. No se agregaron capturas: no se inició la interfaz ni se obtuvo una conexión SQL satisfactoria de la cual capturar resultados.
- Los scripts SQL del repositorio son la fuente del inventario de tablas; no se presentó como hecho el estado real de una base inaccesible.
- Los fragmentos de Mission 01 son extractos del código real, no ejemplos recreados.
- La revisión no incluyó prueba manual de interacción con el usuario, rendimiento, seguridad de red en servidor, backup/restauración ni despliegue a PCs cliente.

## 6. Cambios de esta jornada y Git

Este documento es el único archivo nuevo de la actividad. Al inicio había tres commits locales por delante de `origin/main`, una edición no comprometida de `NEXUS.windowsforms/GameForm.cs`, eliminaciones previas y varios archivos/directorios sin seguimiento. Se conservaron. La revisión no incluye esas modificaciones preexistentes en su commit ni sube artefactos binarios o archivos sin seguimiento.

## Fuentes técnicas para la propuesta de infraestructura

- [Requisitos de hardware/software de SQL Server 2025 — Microsoft Learn](https://learn.microsoft.com/en-us/sql/sql-server/install/hardware-and-software-requirements-for-installing-sql-server-2025?view=sql-server-ver17)
- [Ediciones y límites de SQL Server 2025 — Microsoft Learn](https://learn.microsoft.com/en-us/sql/sql-server/editions-and-components-of-sql-server-2025?view=sql-server-ver17)
- [Compatibilidad de .NET 10 en Windows — Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/core/install/windows)
- [Protocolos de red de SQL Server — Microsoft Learn](https://learn.microsoft.com/en-us/sql/sql-server/install/network-protocols-and-network-libraries?view=sql-server-ver16)
- [Configurar Firewall de Windows para acceso a SQL Server — Microsoft Learn](https://learn.microsoft.com/en-us/sql/sql-server/install/configure-the-windows-firewall-to-allow-sql-server-access?view=sql-server-ver15)
