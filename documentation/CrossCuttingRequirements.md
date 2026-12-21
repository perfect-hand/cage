# Cross-Cutting Requirements

## Development Pipeline

All software needed to develop, build, package and deploy CaGE should be

* documented in the README (`/README.md`), enabling developers to set up their development environment
* automatically installed using Powershell, if feasible (`/build/InstallTools.ps1`)
* logged for diagnostics purposes (`/build/ShowDebugInfo.ps1`)

All steps for building, packaging and deploying CaGE should be

* automated using Powershell (`/build`), which can be executed locally if necessary
* integrated in a GitHub Actions workflow (`/.github/workflows`)

All necessary environment setup, such as environment variables and secrets, should be

* documented in the README (`/README.md`), enabling developers to set up their development environment
* documented in infrastructure documentation (`/documentation`), to be able to reproduce development, test and production environments

## Platform Features

All main CaGE platform features (such as attributes, tags, cards) should

* support data versioning through title versions, if applicable
* allow users to perform CRUD operations
* log CRUD operations on backend side
* covered by endpoint tests, not just unit tests
* reflected in the title version overview
* reflected in the privacy policy
* enforce reasonable fair-use data limits
* enforce organization access rules
* request explicit confirmation before destructive actions
* provide default data sorting
* provide data filtering
* allow users to find references, where applicable
