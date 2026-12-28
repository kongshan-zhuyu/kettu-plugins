$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("System.dll","System.Core.dll","System.Web.Extensions.dll","System.Drawing.dll","System.Windows.Forms.dll","WPF\WindowsBase.dll","WPF\PresentationCore.dll","WPF\PresentationFramework.dll","System.Xaml.dll") | ForEach-Object { "/reference:$fx\$_" }
Push-Location -LiteralPath $PSScriptRoot
try {
    $out = Join-Path $PSScriptRoot 'out'
    [System.IO.Directory]::CreateDirectory($out) | Out-Null
    # Set awareness before WPF initializes, including when Main belongs to a Window.
    @'
<assembly xmlns="urn:schemas-microsoft-com:asm.v1" manifestVersion="1.0">
  <assemblyIdentity name="KettuPulse" version="1.5.1.0" processorArchitecture="amd64" type="win32" />
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v3">
    <security><requestedPrivileges>
      <requestedExecutionLevel level="asInvoker" uiAccess="false" />
    </requestedPrivileges></security>
  </trustInfo>
  <application xmlns="urn:schemas-microsoft-com:asm.v3">
    <windowsSettings>
      <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/pm</dpiAware>
      <dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2,PerMonitor</dpiAwareness>
    </windowsSettings>
  </application>
</assembly>
'@ | Set-Content -LiteralPath "$out\pulse.manifest" -Encoding ASCII
    $iconArgs = @()
    if (Test-Path -LiteralPath pulse.ico -PathType Leaf) { $iconArgs += "/win32icon:pulse.ico" }
    & "$fx\csc.exe" /nologo /warnaserror+ /target:winexe /platform:x64 /optimize+ /codepage:65001 @iconArgs /win32manifest:out\pulse.manifest /out:out\KettuPulse.exe @refs Appearance.cs Pulse.cs PulseActions.cs NativeStdio.cs RemoteSnapshot.cs PulseState.cs Monitor.cs Checks.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
    $assembly = [Reflection.AssemblyName]::GetAssemblyName("$out\KettuPulse.exe")
    $version = $assembly.Version.ToString()
    $fileVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo("$out\KettuPulse.exe").FileVersion
    $manifestVersion = ([xml](Get-Content -LiteralPath "$out\pulse.manifest" -Raw)).assembly.assemblyIdentity.version
    # PowerShell Core can report ProcessorArchitecture=None. Read the PE machine directly.
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead("$out\KettuPulse.exe"))
    try {
        $reader.BaseStream.Position = 0x3c
        $reader.BaseStream.Position = $reader.ReadInt32()
        $amd64 = $reader.ReadUInt32() -eq 0x4550 -and $reader.ReadUInt16() -eq 0x8664
    } finally { $reader.Dispose() }
    if (-not $amd64 -or $version -ne $fileVersion -or $version -ne $manifestVersion) {
        throw 'Unexpected architecture or inconsistent assembly, file and manifest versions'
    }
    Write-Output "KettuPulse $version Amd64 assembly, file and manifest verified"
    $test = Start-Process -FilePath "$out\KettuPulse.exe" -WorkingDirectory $out -ArgumentList '--test "..\..\..\plugins\kettu-pulse\plugin.json"' -PassThru -Wait -WindowStyle Hidden
    if (Test-Path -LiteralPath "$out\checks.txt") { Get-Content -LiteralPath "$out\checks.txt" -Encoding UTF8 }
    if ($test.ExitCode -ne 0) { throw "Offline checks failed ($($test.ExitCode))" }
} finally {
    Pop-Location
}
