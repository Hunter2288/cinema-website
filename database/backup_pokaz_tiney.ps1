param(
    [string]$ServerInstance = 'localhost\SQLEXPRESS',
    [ValidatePattern('^[A-Za-z0-9_]+$')][string]$DatabaseName = 'PokazTiney',
    [string]$BackupDirectory = (Join-Path $PSScriptRoot 'backups'),
    [ValidateRange(1, 3650)][int]$RetentionDays = 30
)

$ErrorActionPreference = 'Stop'
$sqlcmd = Get-Command 'sqlcmd' -ErrorAction Stop
$resolvedDirectory = [System.IO.Path]::GetFullPath($BackupDirectory)
if (-not (Test-Path -LiteralPath $resolvedDirectory -PathType Container)) {
    New-Item -ItemType Directory -Path $resolvedDirectory -Force | Out-Null
}

$timestamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$backupPath = Join-Path $resolvedDirectory "${DatabaseName}_${timestamp}.bak"
$escapedBackupPath = $backupPath.Replace("'", "''")
$backupQuery = "BACKUP DATABASE [$DatabaseName] TO DISK = N'$escapedBackupPath' WITH INIT, CHECKSUM, STATS = 10; RESTORE VERIFYONLY FROM DISK = N'$escapedBackupPath' WITH CHECKSUM;"

& $sqlcmd.Source -S $ServerInstance -E -b -Q $backupQuery
if ($LASTEXITCODE -ne 0) { throw "SQL Server backup or verification failed (sqlcmd exit code $LASTEXITCODE)." }

$cutoff = (Get-Date).AddDays(-$RetentionDays)
Get-ChildItem -LiteralPath $resolvedDirectory -File -Filter "${DatabaseName}_*.bak" |
    Where-Object { $_.LastWriteTime -lt $cutoff -and [System.IO.Path]::GetDirectoryName($_.FullName) -eq $resolvedDirectory } |
    Remove-Item -Force

Write-Output "Backup verified: $backupPath"
