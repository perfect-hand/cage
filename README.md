# cage
Backend, editor frontend and libraries of the CArd Game Engine (CAGE).

## Game mode triggers

Triggers are a separate resource from game modes. Read and replace a game's trigger
collection at `/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameModeId}/triggers`
using `GET` and `PUT`. Each trigger has an ID, event name, conditions and actions; the server
assigns IDs to new triggers, and clients retain them when editing or reordering. Game-mode
requests and responses contain only game-mode data.

The Azure Table `Triggers` stores owner-independent snapshots keyed by title version, owner
type and owner ID. A manifest identifies the active generation and its row count, including
for empty collections; each definition occupies a separate ordered row. Before changing a
snapshot the service snapshots direct children without their own manifest, so descendants
retain their prior state. Trigger definitions have a per-row size limit, not a collection
size limit. Physical version, title and organization deletion removes their trigger rows.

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
