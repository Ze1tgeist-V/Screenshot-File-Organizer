param([switch]$Test, [switch]$Preview, [switch]$RecycleTest, [switch]$Gallery, [switch]$QuickTest)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$modelChecks = @{
    'model\pe.onnx' = 'E50F07F13DD5A882467F081D8DAD51639B3CB84F5F1A8A1C592EB1A7381A8A81'
    'labels.bin' = 'ECD89A11043954B528B1DB7192BD4D1C3CB79C272C5FB7DBEC29D9219D90A2A2'
}
foreach ($entry in $modelChecks.GetEnumerator()) {
    if ((Get-FileHash -LiteralPath $entry.Key -Algorithm SHA256).Hash -ne $entry.Value) {
        throw "The bundled file $($entry.Key) does not match this release. See docs/models.md."
    }
}
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$out = Join-Path (Split-Path $PSScriptRoot) 'bin'
[void][IO.Directory]::CreateDirectory($out)
$sdk = Get-ChildItem -Path "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" -ErrorAction SilentlyContinue |
    Sort-Object { [version]$_.Directory.Name } -Descending | Select-Object -First 1
$refs = @('System.Security','System.Web.Extensions','System.IO.Compression','System.Xml.Linq','System.Runtime','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime',
         'System.Collections','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','System.Xaml','System.Drawing') |
         ForEach-Object { "/r:$fx\$_.dll" }
if ($sdk) { $refs += "/r:$($sdk.FullName)" }
else {
    foreach($ns in 'Foundation','Media','Graphics','Globalization','Storage','AI','Data') {
        $refs += "/r:$env:windir\System32\WinMetadata\Windows.$ns.winmd"
    }
}
function Build-Binary([string[]]$Options) {
    & "$fx\csc.exe" /nologo /warn:4 /warnaserror+ /optimize+ /codepage:65001 /platform:anycpu @refs @Options
    if ($LASTEXITCODE) { throw 'Compilation failed' }
}
$refs += '/resource:labels.bin,labels.bin'
$refs += @('/resource:model\pe.onnx,pe.onnx','/resource:model\classes.txt,classes.txt','/resource:model\NOTICE.txt,NOTICE.txt','/resource:model\LICENSE.PE.txt,LICENSE.PE.txt')
$source = @(Get-ChildItem -Filter '*.cs' -File | ForEach-Object Name)
if ($RecycleTest) {
    Build-Binary (@('/target:exe',"/out:$out\RecycleTest.exe",'/main:RecycleTest',"/r:$fx\Microsoft.CSharp.dll",'tests\RecycleTest.cs') + $source)
    & "$out\RecycleTest.exe"
    if ($LASTEXITCODE) { throw 'Windows did not confirm recycling the disposable sample.' }
    return
}
if ($Test -or $QuickTest) {
    Build-Binary (@('/target:exe',"/out:$out\Tests.exe",'/main:Tests','tests\Tests.cs') + $source)
    if ($QuickTest) { & "$out\Tests.exe" '--quick' }
    else { & "$out\Tests.exe" }
    if ($LASTEXITCODE) { throw 'Tests failed' }
    return
}
Build-Binary @('/target:exe',"/out:$out\Icon.exe",'build\Icon.cs')
& "$out\Icon.exe" "$out\app.ico"
if ($LASTEXITCODE) { throw 'Icon build failed' }
$ui = @('/resource:Main.xaml,Main.xaml',"/win32icon:$out\app.ico",'/win32manifest:app.manifest')
if ($Preview -or $Gallery) {
    Build-Binary ($ui + @('/target:exe',"/out:$out\Preview.exe",'/main:Preview','tests\Preview.cs') + $source)
    if ($Gallery) { & "$out\Preview.exe" "$out" '--gallery' }
    else { & "$out\Preview.exe" "$out" }
    if ($LASTEXITCODE) { throw 'UI tests failed' }
} else {
    Build-Binary ($ui + @('/target:winexe',"/out:$out\ScreenshotFileOrganizer.exe",'/main:Organizer.Program') + $source)
    Get-Item -LiteralPath "$out\ScreenshotFileOrganizer.exe" | Select-Object FullName,Length
}
} finally { Pop-Location }
