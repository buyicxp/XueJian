param([switch]$Check,[switch]$Drag)
$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
$compiler="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$flags=@('/nologo','/utf8output','/platform:x64','/optimize+','/win32manifest:src\app.manifest','/r:Accessibility.dll','/win32icon:assets\moon-heart.ico')
foreach ($key in 'sun','night','forest','dusk') { $flags+="/resource:assets\$key.png,$key" }
if ($Check) {
  & $compiler @flags /define:VERIFY /out:checks\verify.exe /main:Xuedi.Verify src\*.cs checks\Verify.cs
  if ($LASTEXITCODE -ne 0) { throw "Check build failed" }
  if ($Drag) { & .\checks\verify.exe --drag } else { & .\checks\verify.exe }
} else {
  & $compiler @flags /out:雪笺.exe /target:winexe src\*.cs
}
if ($LASTEXITCODE -ne 0) { throw "Build or test failed" }
