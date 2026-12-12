param(
    [Parameter(Mandatory = $true)][string]$BackupFile,
    [string]$ServerInstance = 'localhost\SQLEXPRESS',
    [ValidatePattern('^[A-Za-z0-9_]+$')][string]$TargetDatabaseName = 'PokazTiney_Restore',
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9_]+$')][string]$DataLogicalName,
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9_]+$')][string]$LogLogicalName,
    [Parameter(Mandatory = $true)][string]$DataDirectory,
    [Parameter(Mandatory = $true)][string]$LogDirectory
)

$ErrorActionPreference = 'Stop'
$sqlcmd = Get-Command 'sqlcmd' -ErrorAction Stop
$resolvedBackup = (Resolve-Path -LiteralPath $BackupFile -ErrorAction Stop).Path
$resolvedDataDirectory = [System.IO.Path]::GetFullPath($DataDirectory)
$resolvedLogDirectory = [System.IO.Path]::GetFullPath($LogDirectory)
foreach ($directory in @($resolvedDataDirectory, $resolvedLogDirectory)) {
    if (-not (Test-Path -LiteralPath $directory -PathType Container)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }
}

$existsQuery = "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$TargetDatabaseName') IS NULL THEN 0 ELSE 1 END;"
$existsOutput = & $sqlcmd.Source -S $ServerInstance -E -b -h -1 -W -Q $existsQuery
if ($LASTEXITCODE -ne 0) { throw 'Could not check whether the restore target database exists.' }
if (($existsOutput -join '').Trim() -ne '0') { throw "Target database '$TargetDatabaseName' already exists. Choose a new target name; this script never overwrites a database." }

$escapedBackup = $resolvedBackup.Replace("'", "''")
$dataFile = Join-Path $resolvedDataDirectory "${TargetDatabaseName}.mdf"
$logFile = Join-Path $resolvedLogDirectory "${TargetDatabaseName}_log.ldf"
$escapedData = $dataFile.Replace("'", "''")
$escapedLog = $logFile.Replace("'", "''")
$restoreQuery = "RESTORE DATABASE [$TargetDatabaseName] FROM DISK = N'$escapedBackup' WITH MOVE N'$DataLogicalName' TO N'$escapedData', MOVE N'$LogLogicalName' TO N'$escapedLog', RECOVERY, CHECKSUM, STATS = 10;"

& $sqlcmd.Source -S $ServerInstance -E -b -Q $restoreQuery
if ($LASTEXITCODE -ne 0) { throw "Database restore failed (sqlcmd exit code $LASTEXITCODE)." }

Write-Output "Restored and recovered as a separate database: $TargetDatabaseName"
