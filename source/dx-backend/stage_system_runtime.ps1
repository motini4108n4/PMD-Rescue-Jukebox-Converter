param([Parameter(Mandatory=$true)][string]$FrozenDir,[Parameter(Mandatory=$true)][string]$NewDir)
# Only use on a new independent onedir freeze; never on an installed distribution.
if(Test-Path -LiteralPath $NewDir){throw "NewDir must not exist"}
New-Item -ItemType Directory -Path $NewDir | Out-Null
Get-ChildItem -LiteralPath $FrozenDir | Where-Object Name -ne '_internal' | Copy-Item -Destination $NewDir -Recurse
New-Item -ItemType Directory -Path (Join-Path $NewDir '_internal')|Out-Null
Get-ChildItem -LiteralPath (Join-Path $FrozenDir '_internal') | Where-Object {$_.Name -notmatch '^(api-ms-win-.*\.dll|ucrtbase\.dll|MSVCP140\.dll|VCRUNTIME140(_1)?\.dll)$'} | Copy-Item -Destination (Join-Path $NewDir '_internal') -Recurse
