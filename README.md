# GenDesc for SkyCD

GenDesc generates NFO files and formatted descriptions from editable templates using catalog entry facts. It adds template and automatic translator settings to Options, desktop commands for selected entries, and CLI commands for NFO and description generation.

Install **GenDesc** from the SkyCD Marketplace. Existing GenDesc settings and templates use the same plugin identity.

## Build and test

Use the .NET 10 SDK. Clone the SkyCD host at `main` into `.host/SkyCD`, or set the MSBuild property `SkyCDHostRoot` to an existing checkout. Restore with `dotnet restore --locked-mode`, then run `dotnet test --configuration Release --no-restore`.

GenDesc is licensed under the GNU Library General Public License, version 2 or any later version. See [LICENSE](LICENSE) for the license text and [NOTICE](NOTICE) for third-party notices. The source corresponding to each Marketplace package is available from the matching version tag in this repository.
