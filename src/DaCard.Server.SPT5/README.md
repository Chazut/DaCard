# DaCard server for SPT 5.0

Build with the .NET 10 SDK from the repository root.

```powershell
dotnet build src/DaCard.Server.SPT5 -c Release -p:Spt5Root="D:\Games\SPT5"
```

Use the server assets from DaCard 2.1.0, including the SQLite libraries, native runtimes, defaults, bundles, trader and dashboard. Replace the server DLL in `SPT_Runtime/user/mods/Guro-DaCard` with `src/DaCard.Server.SPT5/bin/Release/net10.0/DaCard.Server.dll`. Start with a separate data directory for SPT 5.

Use the matching [IL2CPP client](../DaCard.Client.SPT5/README.md). Install the SPT 5 build of DaCard Fixes alongside this port for Fence overload resolution and client texture cleanup. The server shares its sources with the 4.1 project. Its SPT 5 trader takes the required price coefficients from Therapist's first loyalty level.
