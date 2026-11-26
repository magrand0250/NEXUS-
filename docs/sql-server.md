# Persistencia SQL Server de NEXUS

## Alcance

WinForms usa `Microsoft.Data.SqlClient` mediante `SqlServerSaveGameRepository`; los formularios no ejecutan SQL. `GameSaveSnapshot` conserva la posición, salud, energía, monedas, eliminaciones, armas, llave, ubicación, monstruos vivos y botín. Al cerrar una partida, el estado JSON y sus proyecciones relacionales se guardan en una sola transacción. El menú permite iniciar una partida nueva, consultar y continuar partidas y eliminar una ranura. `GameStateJson` conserva detalles de la partida en tiempo real; las demás tablas permiten listar y consultar atributos centrales sin deserializar el JSON.

## Esquema y scripts

El esquema contiene `SaveGame`, `Explorer`, `ExplorerAccount`, `Mission`, `MissionProgress`, `InventoryItem`, `Zone` y `ZoneProgress`. `ExplorerAccount` conserva oro, estrellas, experiencia y bajas por nombre de explorador, fuera de las ranuras individuales. `sql/001_create_database.sql` crea el esquema completo para una instalación nueva. En una base existente, la aplicación inicializa `ExplorerAccount` al usar mapas o partidas y recupera progreso de las ranuras anteriores. Si el usuario SQL no tiene permiso para crear tablas, un administrador puede ejecutar una vez `sql/003_explorer_account_progress.sql`. `sql/002_verify_database.sql` muestra el progreso de las cuentas.

## Conexión local

1. Instalar/iniciar SQL Server Database Engine y ejecutar los scripts indicados con una cuenta administradora.
2. Dar a la cuenta de Windows que ejecuta NEXUS permisos `SELECT`, `INSERT`, `UPDATE` y `DELETE` sobre la base `NEXUS` (o usar una cuenta SQL de mínimo privilegio).
3. La aplicación usa `NEXUS_SQLSERVER` si está definida. Si no, intenta la instancia local `SQLEXPRESS` con autenticación integrada (`Server=.\SQLEXPRESS;Database=NEXUS;Integrated Security=True;Encrypt=Optional;TrustServerCertificate=True`). Para otra instancia, definir `NEXUS_SQLSERVER` antes de abrir NEXUS. Ejemplo:

   ```powershell
   $env:NEXUS_SQLSERVER = 'Server=.\SQLEXPRESS;Database=NEXUS;Integrated Security=True;Encrypt=Optional;TrustServerCertificate=True'
   dotnet run --project .\NEXUS.windowsforms\NEXUS.windowsforms.csproj
   ```

   Este ejemplo local usa el nombre de instancia local y permite negociar el cifrado que requiera Express, confiando en el certificado local de desarrollo. Para otra instancia, cambiar `.` por el nombre del servidor y `SQLEXPRESS` por el nombre configurado. En servidores compartidos/de producción, instalar un certificado confiable y usar `Encrypt=True;TrustServerCertificate=False`. No guardar cadenas con contraseñas en Git, archivos de proyecto o logs. Con autenticación SQL, guardar la variable en el gestor de secretos del sistema operativo y limitar permisos; no poner la contraseña directamente en un comando persistente.
4. En el menú de NEXUS, elegir **Iniciar**. La memoria permite continuar, crear o eliminar una ranura. Al salir, se guardan en una transacción el estado de la misión y el progreso de cuenta. El oro se suma al recoger monedas, las estrellas se conservan por cuenta y los orbes dan 10 EXP (monstruo normal) o 15 EXP (grande).

## Verificación de persistencia

Prueba de supervivencia: crear una partida nueva, avanzar hasta cambiar posición/energía o recoger recursos, cerrar NEXUS, abrir de nuevo, elegir **Continuar** y verificar que el jugador, monstruos y recursos reaparezcan con el mismo estado. Luego comprobar las filas con `sql/002_verify_database.sql` y consultar `SaveGame`, `Explorer`, `MissionProgress`, `InventoryItem` y `ZoneProgress`. Verificar la eliminación desde el menú y confirmar que las filas dependientes se borraron en cascada.

Para validar los rangos del estado, los nombres de perfil y los errores de conexión sin modificar la base de datos, ejecutar:

```powershell
dotnet run --project .\NEXUS.windowsforms.Tests\NEXUS.windowsforms.Tests.csproj --configuration Release
```

La prueba opcional de guardar/cargar/eliminar una ranura usa un nombre y un identificador temporales. Actívala solo con una conexión SQL Server funcional en `NEXUS_SQLSERVER`:

```powershell
$env:NEXUS_ENABLE_SQL_INTEGRATION = '1'
dotnet run --project .\NEXUS.windowsforms.Tests\NEXUS.windowsforms.Tests.csproj --configuration Release
```

El proyecto de pruebas y su lista de comprobaciones están en `NEXUS.windowsforms.Tests/`.

## Estructura y seguridad

- `NEXUS.windowsforms/Persistence/GameSaveSnapshot.cs`: instantánea serializable de la partida.
- `NEXUS.windowsforms/Persistence/SqlServerSaveGameRepository.cs`: lista/carga/guarda/elimina, parametriza valores y agrupa escrituras en transacción serializable.
- `NEXUS.windowsforms/Persistence/SaveGameManagerPanel.cs`: flujo visual de gestión de ranuras.
- `NEXUS.windowsforms/GameForm.cs`: restaura la instantánea y guarda al cerrar.
- `NEXUS_SQLSERVER`: configuración externa; nunca se incluye en el repositorio.

Las consultas usan parámetros tipados. Un fallo en la transacción revierte el conjunto de cambios. El JSON se valida en SQL Server con `ISJSON`; la versión de esquema se registra en `SchemaVersion` para futuras migraciones.
