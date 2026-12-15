$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("System.dll","System.Core.dll","System.Web.Extensions.dll","System.Drawing.dll","System.Windows.Forms.dll","WPF\WindowsBase.dll","WPF\PresentationCore.dll","WPF\PresentationFramework.dll","System.Xaml.dll") | ForEach-Object { "/reference:$fx\$_" }
Push-Location -LiteralPath $PSScriptRoot
try {
    $out = Join-Path $PSScriptRoot 'out'
    [System.IO.Directory]::CreateDirectory($out) | Out-Null
    & "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:out\KettuPulse.exe @refs Pulse.cs Monitor.cs PluginControl.cs Checks.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
    $test = Start-Process -FilePath "$out\KettuPulse.exe" -WorkingDirectory $out -ArgumentList '--test' -PassThru -Wait -WindowStyle Hidden
    if (Test-Path -LiteralPath "$out\checks.txt") { Get-Content -LiteralPath "$out\checks.txt" -Encoding UTF8 }
    if ($test.ExitCode -ne 0) { throw "Offline checks failed ($($test.ExitCode))" }
} finally {
    Pop-Location
}
