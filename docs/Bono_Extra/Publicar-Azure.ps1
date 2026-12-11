[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Subscription,
    [Parameter(Mandatory)][string]$ResourceGroup,
    [Parameter(Mandatory)][string]$WebApp,
    [Parameter(Mandatory)][string]$SqlServer,
    [Parameter(Mandatory)][ValidatePattern('^MarcaSegura_Demo_[A-Za-z0-9_-]+$')][string]$Database,
    [Parameter(Mandatory)][string]$Package,
    [switch]$Deploy
)
$ErrorActionPreference = 'Stop'
if (!(Get-Command az -ErrorAction SilentlyContinue)) { throw 'Se requiere Azure CLI y una sesión del operador.' }
function Azure([string[]]$Arguments) {
    $json = az @Arguments --subscription $Subscription --only-show-errors -o json
    if ($LASTEXITCODE) { throw "Azure CLI falló en $($Arguments[0]) $($Arguments[1])." }
    if ($json) { return (($json -join "`n") | ConvertFrom-Json) }
}
$zip = (Resolve-Path -LiteralPath $Package).Path
if ([IO.Path]::GetExtension($zip) -ne '.zip') { throw 'Proporciona el ZIP de publicación de la API 1.1.0.' }
$site = Azure @('webapp','show','-g',$ResourceGroup,'-n',$WebApp)
$plan = Azure @('appservice','plan','show','--ids',[string]$site.serverFarmId)
$db = Azure @('sql','db','show','-g',$ResourceGroup,'-s',$SqlServer,'-n',$Database)
$config = Azure @('webapp','config','show','-g',$ResourceGroup,'-n',$WebApp)
if ($plan.sku.name -ne 'F1' -or $db.useFreeLimit -ne $true -or $db.freeLimitExhaustionBehavior -ne 'AutoPause') {
    throw 'El destino debe usar App Service F1 y Azure SQL gratuito con AutoPause al agotar la cuota.'
}
if (!$site.httpsOnly -or !$site.identity.principalId -or $config.linuxFxVersion -ne 'DOTNETCORE|10.0' -or
    $config.minTlsVersion -notin @('1.2','1.3')) {
    throw 'El destino requiere HTTPS, TLS 1.2 o superior, .NET 10 Linux e identidad administrada.'
}
$names = Azure @('webapp','config','appsettings','list','-g',$ResourceGroup,'-n',$WebApp,'--query','[].name')
foreach ($name in @('ConnectionStrings__Asistencia','Jwt__Issuer','Jwt__Audience','Jwt__SigningKey','ASPNETCORE_ENVIRONMENT')) {
    if ($names -notcontains $name) { throw "Falta configurar $name en App Service." }
}
$environment = Azure @('webapp','config','appsettings','list','-g',$ResourceGroup,'-n',$WebApp,'--query',"[?name=='ASPNETCORE_ENVIRONMENT'].value | [0]")
if ($environment -ne 'Production') { throw 'Para el servicio publicado, ASPNETCORE_ENVIRONMENT debe ser Production.' }

if (!$Deploy) {
    Write-Output 'Revisión satisfactoria. No se publicó ni se aprovisionaron recursos.'
    return
}
$null = Azure @('webapp','deploy','-g',$ResourceGroup,'-n',$WebApp,'--src-path',$zip,'--type','zip')
$url = "https://$($site.defaultHostName)"
try {
    $response = Invoke-WebRequest -Uri "$url/api/auth/me" -UseBasicParsing -TimeoutSec 30 -MaximumRedirection 0
    throw "La ruta protegida devolvió HTTP $($response.StatusCode) sin autenticación."
}
catch {
    if ($null -eq $_.Exception.Response -or [int]$_.Exception.Response.StatusCode -ne 401) { throw }
}
Write-Output "$url · HTTPS y desafío JWT verificados. Completa la prueba SQL y física desde Android."