# cage
Backend, editor frontend and libraries of the CArd Game Engine (CAGE).

## Starting a match

`POST /matches` accepts a JSON configuration, for example:

```json
{
  "organizationId": "organization-id",
  "titleId": "title-id",
  "titleVersionId": "version-id",
  "gameModeId": "mode-id",
  "gameLevelId": "level-id",
  "players": [
    { "playerIndex": 0, "teamIndex": 0, "playerId": "player-id", "playerType": "Human", "deckId": "deck-id" }
  ]
}
```

`playerType` is `Human` or `AI`. The game backend reads the editor's table storage using
`CAGE_TABLE_STORAGE_URI` or `CAGE_TABLE_STORAGE_CONNECTION_STRING` and writes the initialized
match to blob storage using `CAGE_BLOB_STORAGE_URI` or `CAGE_BLOB_STORAGE_CONNECTION_STRING`.
Both default to local development storage when unset.

## Development Environment Setup

### Install Tools

1. Install Git.
2. Install the .NET 10 SDK.
3. Install Docker.
4. Install Node.js (which includes npm).
5. Install PowerShell.
6. Install the Azure CLI (needed for deployment).
7. Install Visual Studio Code.
8. Run build/InstallTools.ps1 to install the Angular CLI and Azure Static Web Apps CLI.
9. Install Visual Studio Code extensions:
    1. Angular Language Service
    2. C# & C# Dev Kit
    3. Postman
    4. Powershell
    5. EditorConfig
6. Configure Visual Studio Code:
    1. Enable "Editor: Format On Save"

### GitHub Token

At GitHub, create a "Personal access token (classic)" with the scopes "read:packages" and "write:packages", and store it as environment variable `CAGE_GITHUB_TOKEN`.

See the following two links for details:

* https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-container-registry#authenticating-with-a-personal-access-token-classic
* https://docs.github.com/en/authentication/keeping-your-account-and-data-secure/managing-your-personal-access-tokens#creating-a-personal-access-token-classic

Then, set the environment variable `CAGE_GITHUB_USER` to your GitHub user name.

### Azure Client Secret

Set your environment variable `CAGE_AZURE_CLIENT_SECRET` to the app registration client secret obtained from Microsoft Entra.

### Azure Static Web App Deployment Token

Set your environment variable `CAGE_EDITOR_SWA_DEPLOYMENT_TOKEN` to the deployment token of the Azure Static Web App for the editor.
