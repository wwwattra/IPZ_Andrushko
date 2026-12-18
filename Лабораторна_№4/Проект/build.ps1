param([string]$Project = 'all')
$ErrorActionPreference = 'Stop'
$msbuild = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$log = Join-Path $root 'build.log'
$projects = @()
if ($Project -eq 'all') { $projects = 'Server\Server.csproj','Client\Client.csproj','Tests\Tests.csproj' } else { $projects = @($Project) }
'' | Set-Content $log
foreach ($p in $projects) {
  $full = Join-Path $root $p
  if (-not (Test-Path $full)) { continue }
  & $msbuild $full /nologo /v:m /p:Configuration=Release 2>&1 | Out-File -Append -Encoding utf8 $log
  "EXIT $p : $LASTEXITCODE" | Out-File -Append -Encoding utf8 $log
}
'BUILD FINISHED'
