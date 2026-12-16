param(
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version
)
$ErrorActionPreference = 'Stop'
$name = 'ScreenshotFileOrganizer.exe'
$exe = Get-Item -LiteralPath (Join-Path $Folder $name)
$line = (Get-Content -LiteralPath (Join-Path $Folder 'SHA256SUMS.txt') -Raw).TrimEnd()
if ($line -cnotmatch '^([a-fA-F0-9]{64})  ScreenshotFileOrganizer\.exe$') {
    throw 'Missing or malformed checksum for the Windows executable'
}
$expected = $Matches[1]
$actual = (Get-FileHash -LiteralPath $exe.FullName -Algorithm SHA256).Hash
if ($actual -ne $expected) { throw 'The downloaded executable does not match SHA256SUMS.txt' }
# The archived executables were renamed without rebuilding or changing their bytes.
$archived = @{
    '3.0.1' = '24113d3bfe8b975a7ece6d37fb229e288ff4889275f319c3e4f6935990e7cabb'
    '3.0.2' = '58650d00c63e890c6d5ae67e42c29dc7aeafea222744cc3cfe5ee9f6ef071f7d'
}
if ($archived.ContainsKey($Version)) {
    if ($actual -ne $archived[$Version]) { throw 'Archive hash mismatch' }
} elseif ($exe.VersionInfo.ProductName -cne 'Screenshot File Organizer' -or
          $exe.VersionInfo.FileDescription -cne 'Screenshot File Organizer' -or
          $exe.VersionInfo.OriginalFilename -cne $name) {
    throw 'Unexpected Windows product or executable name'
}
if ($exe.VersionInfo.FileVersion -ne "$Version.0" -or
    $exe.VersionInfo.CompanyName -ne 'Convergence Development') {
    throw 'Release version or product details do not match'
}
# Check the assembly metadata without starting the downloaded executable.
$assembly = [System.Reflection.AssemblyName]::GetAssemblyName($exe.FullName)
if ($assembly.Version.ToString() -ne "$Version.0") { throw 'Unexpected assembly version' }
Write-Output "$name v$Version ($($exe.Length) bytes) verified. SHA-256 $actual"
& "$PSScriptRoot/InspectPackage.ps1" -Executable $exe.FullName
