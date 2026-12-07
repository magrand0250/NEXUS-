# NEXUS validation checks

Run the deterministic checks on Windows with the .NET 10 SDK:

```powershell
dotnet run --project .\NEXUS.windowsforms.Tests\NEXUS.windowsforms.Tests.csproj --configuration Release
```

The default run checks explorer-name normalization, the 80-character storage limit, snapshot validation before opening SQL, JSON round-tripping of monster laser/walk state, and an unavailable SQL Server connection. It does not require a database.

To run the save/load/delete integration check against an initialized local database, set `NEXUS_SQLSERVER` and `NEXUS_ENABLE_SQL_INTEGRATION=1` in the current PowerShell session. The integration check creates a uniquely named temporary save, reads it back, deletes it, and removes its temporary profile row.

```powershell
$env:NEXUS_ENABLE_SQL_INTEGRATION = '1'
dotnet run --project .\NEXUS.windowsforms.Tests\NEXUS.windowsforms.Tests.csproj --configuration Release
```

The project never writes a SQL password or connection string to source or test output.
