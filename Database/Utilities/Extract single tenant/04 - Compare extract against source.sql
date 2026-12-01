/*
    Single-tenant extract, optional step 4: prove the kept tenant's data came through unchanged.

    Restore BOTH of these on the same server first:
      - the original backup the extract was made from (e.g. as ProjectFirmaSource)
      - the extract backup from step 3 (e.g. as ProjectFirmaNCRPCheck)

    For every table it compares, between the two databases:
      - tables with TenantID: the kept tenant's row count and content checksum
      - tables without TenantID: the whole table's row count and content checksum

    The content checksum covers every column. Each row gets ONE SHA2-256 digest of BINARY_CHECKSUM
    over its ordinary columns (including the primary key) together with a SHA2-256 hash of each column
    BINARY_CHECKSUM skips or under-reports: all text columns (it ignores trailing spaces), (max)
    types, xml, geometry and geography - so file bytes and map shapes are compared too, and stay
    tied to their row (swapping two files between rows changes both digests). A deliberate tamper
    test (one byte in a file, a trailing space in a name, a nudged shape, one deleted row) was
    flagged on every count.

    A table that cannot be read in either database is reported as an ERROR, never as identical.

    Expected differences (from step 2, by design): dbo.ReleaseNote (orphaned notes removed)
    and the HangFire tables (job history cleared). Anything else is a problem.

    Columns step 2 deliberately blanks (the Keystone client ID/secret) are left out of the
    comparison, so the rest of their table still has to match exactly; the script then checks
    separately that they are blank in the extract.
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
SET NOCOUNT ON;

DECLARE @KeepTenantID    int     = 4;
DECLARE @SourceDatabase  sysname = N'ProjectFirmaSource';
DECLARE @ExtractDatabase sysname = N'ProjectFirmaNCRPCheck';

IF DB_ID(@SourceDatabase) IS NULL OR DB_ID(@ExtractDatabase) IS NULL
    THROW 50000, 'Restore both databases and set @SourceDatabase / @ExtractDatabase.', 1;

-- Columns step 2 blanks on purpose: excluded from the comparison, checked separately below.
CREATE TABLE #Ignored (SchemaName sysname, TableName sysname, ColumnName sysname);
INSERT #Ignored VALUES (N'dbo', N'TenantAttribute', N'KeystoneOpenIDClientIdentifier'),
                       (N'dbo', N'TenantAttribute', N'KeystoneOpenIDClientSecret');

-- Every column (ignored columns excepted) goes into the row digest, either directly (ordinary
-- columns) or as a SHA2-256 hash (text, (max), xml, spatial and legacy LOB columns).
CREATE TABLE #Columns (SchemaName sysname, TableName sysname, ColumnName sysname, IsHashed bit);
DECLARE @sql nvarchar(max) = N'
INSERT #Columns
SELECT s.name, t.name, c.name,
       CASE WHEN c.max_length = -1
              OR ty.name IN (N''xml'', N''geometry'', N''geography'', N''hierarchyid'', N''char'', N''varchar'',
                             N''nchar'', N''nvarchar'', N''text'', N''ntext'', N''image'') THEN 1 ELSE 0 END
FROM ' + QUOTENAME(@SourceDatabase) + N'.sys.tables t
JOIN ' + QUOTENAME(@SourceDatabase) + N'.sys.schemas s ON s.schema_id = t.schema_id
JOIN ' + QUOTENAME(@SourceDatabase) + N'.sys.columns c ON c.object_id = t.object_id
JOIN ' + QUOTENAME(@SourceDatabase) + N'.sys.types ty ON ty.user_type_id = c.user_type_id
WHERE t.is_ms_shipped = 0
  AND NOT EXISTS (SELECT 1 FROM #Ignored i
                  WHERE i.SchemaName = s.name AND i.TableName = t.name AND i.ColumnName = c.name);';
EXEC (@sql);

-- RowExpr: one SHA2-256 digest per row over BINARY_CHECKSUM(ordinary columns, key included) plus
-- each hashed column (NULL marked as 0x00, which no 32-byte hash equals). The per-row digest
-- must be non-linear: BINARY_CHECKSUM alone is XOR-like, so XOR-aggregating it lets values swap
-- between rows undetected.
CREATE TABLE #Tables (SchemaName sysname, TableName sysname, HasTenant bit, RowExpr nvarchar(max));
INSERT #Tables
SELECT SchemaName, TableName, HasTenant,
       N'HASHBYTES(''SHA2_256'', '
       + ISNULL(N'CAST(BINARY_CHECKSUM(' + OrdList + N') AS binary(4))', N'0x')
       + ISNULL(N' + ' + LobList, N'') + N')'
FROM (SELECT SchemaName, TableName,
             MAX(CASE WHEN ColumnName = N'TenantID' THEN 1 ELSE 0 END) AS HasTenant,
             STRING_AGG(CASE WHEN IsHashed = 0 THEN CONVERT(nvarchar(max), QUOTENAME(ColumnName)) END, N', ') AS OrdList,
             STRING_AGG(CASE WHEN IsHashed = 1 THEN CONVERT(nvarchar(max),
                        N'ISNULL(HASHBYTES(''SHA2_256'', CAST(' + QUOTENAME(ColumnName) + N' AS varbinary(max))), 0x00)') END,
                        N' + ') AS LobList
      FROM #Columns
      GROUP BY SchemaName, TableName) x;

-- SourceError/ExtractError: 1 when the table could not be read; such a table never counts as identical.
CREATE TABLE #Results (SchemaName sysname, TableName sysname, Scope varchar(20),
                       SourceRows bigint, ExtractRows bigint, SourceSum int, ExtractSum int,
                       SourceError bit NOT NULL DEFAULT 0, ExtractError bit NOT NULL DEFAULT 0,
                       IsIdentical AS CAST(CASE WHEN SourceError = 0 AND ExtractError = 0
                                                 AND SourceRows = ExtractRows AND SourceSum = ExtractSum
                                                THEN 1 ELSE 0 END AS bit));

DECLARE @schema sysname, @table sysname, @hasTenant bit, @rowExpr nvarchar(max), @where nvarchar(100),
        @db sysname, @rows bigint, @sum int, @failed bit, @isSource bit;

DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT SchemaName, TableName, HasTenant, RowExpr FROM #Tables;
OPEN c; FETCH NEXT FROM c INTO @schema, @table, @hasTenant, @rowExpr;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @where = CASE WHEN @hasTenant = 1 THEN N' WHERE TenantID = @KeepTenantID' ELSE N'' END;
    INSERT #Results (SchemaName, TableName, Scope)
    VALUES (@schema, @table, CASE WHEN @hasTenant = 1 THEN 'kept tenant rows' ELSE 'whole table' END);

    SET @isSource = 1;
    WHILE @isSource IS NOT NULL
    BEGIN
        SET @db = CASE WHEN @isSource = 1 THEN @SourceDatabase ELSE @ExtractDatabase END;
        SET @sql = N'SELECT @rows = COUNT_BIG(*), @sum = ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM(' + @rowExpr + N')), 0)'
                 + N' FROM ' + QUOTENAME(@db) + N'.' + QUOTENAME(@schema) + N'.' + QUOTENAME(@table) + @where + N';';
        SET @failed = 0;
        BEGIN TRY
            EXEC sp_executesql @sql, N'@KeepTenantID int, @rows bigint OUTPUT, @sum int OUTPUT',
                 @KeepTenantID, @rows OUTPUT, @sum OUTPUT;
        END TRY
        BEGIN CATCH
            SELECT @rows = NULL, @sum = NULL, @failed = 1;  -- e.g. table missing in the extract
            DECLARE @err nvarchar(2048) = ERROR_MESSAGE();
            RAISERROR('  %s.%s in %s: %s', 0, 1, @schema, @table, @db, @err) WITH NOWAIT;
        END CATCH

        IF @isSource = 1
            UPDATE #Results SET SourceRows = @rows, SourceSum = @sum, SourceError = @failed
            WHERE SchemaName = @schema AND TableName = @table;
        ELSE
            UPDATE #Results SET ExtractRows = @rows, ExtractSum = @sum, ExtractError = @failed
            WHERE SchemaName = @schema AND TableName = @table;

        SET @isSource = CASE WHEN @isSource = 1 THEN 0 END;
    END
    FETCH NEXT FROM c INTO @schema, @table, @hasTenant, @rowExpr;
END
CLOSE c; DEALLOCATE c;

-- The deliberately blanked columns must be blank in the extract.
CREATE TABLE #BlankCheck (ColumnName nvarchar(400), RowsStillSet bigint);
DECLARE @col sysname;
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT SchemaName, TableName, ColumnName FROM #Ignored;
OPEN c; FETCH NEXT FROM c INTO @schema, @table, @col;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'INSERT #BlankCheck SELECT N''' + @schema + N'.' + @table + N'.' + @col + N''', COUNT_BIG(*) FROM '
             + QUOTENAME(@ExtractDatabase) + N'.' + QUOTENAME(@schema) + N'.' + QUOTENAME(@table)
             + N' WHERE ISNULL(CAST(' + QUOTENAME(@col) + N' AS nvarchar(max)), N'''') <> N'''';';
    EXEC (@sql);
    FETCH NEXT FROM c INTO @schema, @table, @col;
END
CLOSE c; DEALLOCATE c;
SELECT ColumnName AS BlankedColumn,
       CASE WHEN RowsStillSet = 0 THEN 'blank' ELSE '*** STILL SET ***' END AS Status, RowsStillSet
FROM #BlankCheck;

-- Summary
SELECT COUNT(*) AS TablesCompared,
       SUM(CASE WHEN Scope = 'kept tenant rows' THEN SourceRows ELSE 0 END) AS KeptTenantRowsInSource,
       SUM(CASE WHEN Scope = 'kept tenant rows' THEN ExtractRows ELSE 0 END) AS KeptTenantRowsInExtract,
       SUM(CAST(IsIdentical AS int)) AS TablesIdentical,
       SUM(CASE WHEN SourceError = 1 OR ExtractError = 1 THEN 1 ELSE 0 END) AS TablesUnreadable
FROM #Results;

-- Every table that differs or could not be read, flagged expected/unexpected
SELECT CASE WHEN SourceError = 1 OR ExtractError = 1 THEN '*** ERROR ***'
            WHEN SchemaName = N'HangFire' OR (SchemaName = N'dbo' AND TableName = N'ReleaseNote')
            THEN 'expected' ELSE '*** UNEXPECTED ***' END AS Verdict,
       SchemaName + N'.' + TableName AS TableName, Scope,
       SourceRows, ExtractRows, SourceRows - ExtractRows AS RowsMissing,
       CASE WHEN SourceError = 1 OR ExtractError = 1 THEN 'UNREAD'
            WHEN SourceSum = ExtractSum THEN 'same' ELSE 'DIFFERENT' END AS Content
FROM #Results
WHERE IsIdentical = 0
ORDER BY CASE WHEN SourceError = 1 OR ExtractError = 1 THEN 0
              WHEN SchemaName = N'HangFire' OR (SchemaName = N'dbo' AND TableName = N'ReleaseNote') THEN 2
              ELSE 1 END, 2;
GO
