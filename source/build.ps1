param([Parameter(Mandatory=$true)][string]$Destination,
      [Parameter(Mandatory=$true)][string]$RuntimeTemplate)
$ErrorActionPreference='Stop'
$dest=[IO.Path]::GetFullPath($Destination)
$template=(Resolve-Path -LiteralPath $RuntimeTemplate).Path
if(Test-Path -LiteralPath $dest){throw 'Destination must be new.'}
if($dest.StartsWith($template+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Destination must be outside runtime template.'}
New-Item -ItemType Directory -Path $dest | Out-Null
foreach($name in @('backend','shared','hostfxr.dll','data','licenses','tools','dx','README.md','README_EN.md','THIRD_PARTY.md','WINDOWS_RUNTIME.md','LICENSE-GPL-3.0.txt')){
 $p=Join-Path $template $name
 if(Test-Path -LiteralPath $p){Copy-Item -LiteralPath $p -Destination $dest -Recurse}
}
# Existing audited dependencies are retained as replaceable runtime modules; source archives with their own build recipes are supplied separately.
& dotnet build (Join-Path $PSScriptRoot 'PMD_Rescue_Jukebox_Converter.csproj') -c Release -r win-x64 -o $dest --nologo
if($LASTEXITCODE -ne 0){throw 'Build failed.'}
$hashes=Get-ChildItem -LiteralPath $dest -Recurse -File | ForEach-Object {@{path=$_.FullName.Substring($dest.Length+1);sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}}
$hashes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $dest 'runtime-hashes.json') -Encoding UTF8
Write-Output $dest

