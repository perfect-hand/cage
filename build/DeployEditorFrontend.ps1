Import-Module $PSScriptRoot/GetVersionNumber.psm1

$VersionNumber = Get-VersionNumber

Set-Location $PSScriptRoot/../source/cage-editor


Write-Output "`Writing configuration files..."

"export const version = '$VersionNumber';" | Out-File -FilePath .\src\environments\version.production.ts
$GameBackendHost = az containerapp show --name cagegame-dev-ca --resource-group cagegame-dev-rg --query properties.configuration.ingress.fqdn -o tsv
if ($LASTEXITCODE -ne 0 -or -not $GameBackendHost) {
    throw "Could not determine the game backend URL."
}
"export const gameBackendUrl = 'https://$GameBackendHost';" | Out-File -FilePath .\src\environments\game-backend-url.production.ts


Write-Output "`Installing editor frontend packages..."

npm ci


Write-Output "`Building editor frontend..."

ng build


Write-Output "`Deploying editor frontend to Azure Static Web App..."

swa deploy cageeditor-dev-stapp `
    --env production `
    --deployment-token $env:CAGE_EDITOR_SWA_DEPLOYMENT_TOKEN


Set-Location $PSScriptRoot
