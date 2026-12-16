param(
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version
)
$ErrorActionPreference = 'Stop'
$name = 'ConvergenceFileOrganizer.exe'
$exe = Get-Item -LiteralPath (Join-Path $Folder $name)
$line = (Get-Content -LiteralPath (Join-Path $Folder 'SHA256SUMS.txt') -Raw).TrimEnd()
if ($line -cnotmatch '^([a-fA-F0-9]{64})  ConvergenceFileOrganizer\.exe$') {
    throw 'Missing or malformed checksum for the Windows executable'
}
$expected = $Matches[1]
$actual = (Get-FileHash -LiteralPath $exe.FullName -Algorithm SHA256).Hash
if ($actual -ne $expected) { throw 'The downloaded executable does not match SHA256SUMS.txt' }
if ($exe.VersionInfo.FileVersion -ne "$Version.0" -or
    $exe.VersionInfo.ProductName -ne 'Convergence File Organizer' -or
    $exe.VersionInfo.CompanyName -ne 'Convergence Development') {
    throw 'Release version or product details do not match'
}
# Check the assembly metadata without starting the downloaded executable.
$assembly = [System.Reflection.AssemblyName]::GetAssemblyName($exe.FullName)
if ($assembly.Version.ToString() -ne "$Version.0") { throw 'Unexpected assembly version' }
Write-Output "$name v$Version ($($exe.Length) bytes) verified. SHA-256 $actual"
& "$PSScriptRoot/InspectPackage.ps1" -Executable $exe.FullName
