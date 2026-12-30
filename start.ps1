param([switch]$ExistingSql,[switch]$ApiOnly)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(!$ExistingSql){
 . ./local.ps1
 docker compose up -d --wait
 if($LASTEXITCODE){throw "Start Docker Desktop and check SQL container logs."}
}
if(!$ApiOnly){
 Push-Location frontend
 npm.cmd ci
 if($LASTEXITCODE){throw "npm install failed"}
 Start-Process npm.cmd -ArgumentList 'run dev' -WindowStyle Hidden
 Pop-Location
}
dotnet run --project backend/SFMS.API --urls http://127.0.0.1:5192
