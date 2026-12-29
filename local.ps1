$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
if(Test-Path ../.dotnet/dotnet.exe){
 $env:DOTNET_ROOT=(Resolve-Path ../.dotnet).Path
 $env:PATH="$env:DOTNET_ROOT;$env:PATH"
}
function New-DemoSecret {
 $bytes=New-Object byte[] 36
 [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
 return [Convert]::ToBase64String($bytes)+'aA2!'
}
if (!(Test-Path .secrets.local)) {
 @{key=New-DemoSecret;sql=New-DemoSecret} | ConvertTo-Json | Set-Content .secrets.local
}
$settings=Get-Content .secrets.local -Raw | ConvertFrom-Json
$env:JwtKey=$settings.key
$env:MSSQL_SA_PASSWORD=$settings.sql
$env:ASPNETCORE_ENVIRONMENT="Development"
$env:DemoPassword='School2026!'
$env:ConnectionStrings__School="Server=127.0.0.1,15433;Database=SFMS_Demo;User ID=sa;Password=$env:MSSQL_SA_PASSWORD;Encrypt=True;TrustServerCertificate=True;Connect Timeout=10"
$env:ASPNETCORE_URLS="http://127.0.0.1:5192"
