# Scan release binaries without starting the program or printing matched values.
param([Parameter(Mandatory)][string]$Executable)
$ErrorActionPreference = 'Stop'
$rules = [ordered]@{
    'personal path' = '(?i)(?:[A-Z]:[\\/]+(?:Users|Documents and Settings)[\\/]+|/(?:Users|home)/)[^/\x00\\\r\n ]+'
    'email' = '(?i)[a-z0-9_.+-]{1,64}@[a-z0-9.-]{1,128}\.[a-z]{2,20}\b'
    'credential' = '(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[a-zA-Z0-9_]{30,}|AKIA[A-Z0-9]{16}|AIza[\w-]{32,}|sk-[\w-]{20,}|hf_[a-zA-Z0-9]{24,}|xox[bpars]-[A-Za-z0-9-]{15,}|-----BEGIN (?:[A-Z0-9 ]+ )?PRIVATE KEY-----)'
    'credential assignment' = '(?i)(?:password|api[_ -]?key|client[_ -]?secret|access[_ -]?token|accountkey)\s*[:=]\s*["'']?[a-zA-Z0-9_./+=-]{8,}'
    'debug information' = '(?i)(?:[a-z]:[\\/][^<>:\x00\r\n]{2,200}\.pdb\b|\\\.git\\|\\\.ssh\\)'
}
function Test-Content([byte[]]$Data, [string]$Name) {
    $findings = @()
    foreach ($mode in 0,1,2) {
        $text = if ($mode -eq 0) { [Text.Encoding]::Latin1.GetString($Data) }
                else { [Text.Encoding]::Unicode.GetString($Data,$mode-1,$Data.Length-($mode-1)) }
        foreach ($rule in $rules.GetEnumerator()) {
            if ([regex]::IsMatch($text, $rule.Value, [Text.RegularExpressions.RegexOptions]::None, [TimeSpan]::FromSeconds(30))) {
                $findings += $rule.Key
            }
        }
    }
    if ($findings) { throw "$Name needs manual review. Matched categories: $($findings -join ', ')" }
    Write-Output "$Name passed the text checks ($($Data.Length) bytes)."
}
$bytes = [IO.File]::ReadAllBytes((Get-Item -LiteralPath $Executable).FullName)
Test-Content $bytes 'Windows executable'
$utf8 = [Text.Encoding]::Latin1.GetString($bytes)
foreach ($relative in 'model/pe.onnx','labels.bin','model/LICENSE.PE.txt','model/NOTICE.txt') {
    $data = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "../$relative")).Path)
    Test-Content $data $relative
    if (!$utf8.Contains([Text.Encoding]::Latin1.GetString($data),[StringComparison]::Ordinal)) {
        throw "The executable does not contain the expected resource: $relative"
    }
}
Write-Output 'The embedded models and notices match the repository byte for byte.'
