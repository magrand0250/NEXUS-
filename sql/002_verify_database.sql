USE NEXUS;
GO
SELECT t.name AS Tabla, SUM(p.rows) AS Filas
FROM sys.tables AS t JOIN sys.partitions AS p ON p.object_id=t.object_id
WHERE p.index_id IN (0,1) GROUP BY t.name ORDER BY t.name;
SELECT ZoneId,Code,Name,SortOrder FROM dbo.Zone ORDER BY SortOrder;
SELECT MissionId,Code,Name FROM dbo.Mission;
SELECT ExplorerName,Gold,Stars,Experience,TotalKills,UpdatedAt FROM dbo.ExplorerAccount ORDER BY ExplorerName;
GO
