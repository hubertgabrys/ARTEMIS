# AGENTS.md: eclipse_script

These instructions apply to `eclipse_script/` and add to the repository-wide rules in the root `AGENTS.md`. Paths below are relative to `eclipse_script/` unless they start from the repository root.

## Target

- The production target is Varian ESAPI 19.0 on .NET Framework 4.8, x64. Compile and validate against the ESAPI 19.0 assemblies in `ESAPI-19.0/` and the installed Online Help on the licensed Windows workstation. Do not treat older ESAPI references as the target runtime.
- Put ESAPI- and WPF-independent logic in `USZ_ARTEMIS/Core/` and cover it in `USZ_ARTEMIS.Core.Tests/`.
- Keep Varian, WPF, and Eclipse-dependent code in `USZ_ARTEMIS/` outside `Core/`. Do not add those references to `Core/` or the offline test solution.

## Local-Only Inputs

`ESAPI-19.0/` (the proprietary Varian assemblies) and `reference/` (the converted ESAPI 19.0 documentation) are gitignored. They exist only on the developer workstation, so fresh clones, cloud agents, and GitHub Actions do not have them. CI therefore runs only the offline tests; the plugin itself is built in Visual Studio on the licensed workstation.

- If `ESAPI-19.0/` is missing, `USZ_ARTEMIS.sln` cannot build. Run only the offline tests and state that the full build was not run.
- If `reference/` is missing, do not answer ESAPI questions from memory or from other ESAPI versions. State that the 19.0 reference was unavailable and list the types and members that still need verification.

## Shared Core Sources

- `USZ_ARTEMIS/Core/` is a folder of the main project, not a separate assembly. Its files compile into the single ESAPI plugin DLL, and `USZ_ARTEMIS.Core.Tests` compiles the same files as linked source. There is no `USZ_ARTEMIS.Core.dll` to build, embed, or deploy.
- Code under `Core/` must not use ESAPI, WPF, or other Windows-only APIs. The offline test build fails if it does. Keep the `USZ_ARTEMIS.Core.*` namespaces.
- Code under `Core/` must also compile in the plugin as C# 7.3 on .NET Framework 4.8. The offline build uses a newer compiler and runtime and does not catch newer language features or APIs; the Windows build of `USZ_ARTEMIS.sln` does.
- When adding a file under `Core/`, add a matching `<Compile Include>` entry to `USZ_ARTEMIS.csproj`. The test project picks up every file under `Core/` automatically.
- An ESAPI-independent helper that belongs to one workflow may stay outside `Core/`. Test it by linking that file in `USZ_ARTEMIS.Core.Tests.csproj`, as done for the launchers and plan-copy helpers.
- Do not reintroduce a separate Core project or Costura-embedded Core assembly without an explicit packaging decision.

## Using the Local ESAPI References

The read-only references are under `reference/`. Read each directory's `AGENTS.md` or `README.md` before relying on it.

- Use `reference/esapi-19/symbols.tsv` to locate ESAPI 19.0 types, members, enum values, and their reference files. Open the matching `API/<Type>.md` or `Types/<Type>.md` for exact declarations, parameters, return values, and remarks.
- Use `reference/esapi-19/guide/02-eclipse-scripting-api.md` for compatibility, assembly versions, upgrade instructions, and the 19.0 breaking changes. The other guide chapters cover scripting, automation, and deployment workflows.
- Search the references instead of scanning the whole archive manually. For example, from the repository root:

```bash
rg -n 'GetDVHCumulativeData|PlanSetup' eclipse_script/reference/esapi-19/symbols.tsv
rg -n 'AddCouchStructures' eclipse_script/reference/esapi-19/API/StructureSet.md
rg -n 'Breaking Changes|Plan Checker' eclipse_script/reference/esapi-19/guide
```

- Keep the version boundary explicit in reasoning and handoff notes. The 19.0 API reference supplies member-level declarations; guide examples can retain older signatures, so prefer the member reference and supplied 19.0 assemblies when they differ.
- Do not guess undocumented configuration names or dictionary keys. Verify exact signatures and behavior against the ESAPI 19.0 reference and assemblies, and validate clinical behavior on the licensed Eclipse 19.0 workstation; if that is unavailable, state the uncertainty and required verification.
- Treat source links, version labels, and printed guide page references in these files as provenance. Cite the specific local reference and version when it materially informs an implementation decision.
- Do not modify, regenerate, redistribute, or add files under `reference/` as part of normal feature work. These references inform implementation but do not replace compilation against the intended assemblies, Eclipse integration tests, commissioning, or clinical validation.

## Build and Test

- Run the cross-platform tests from `eclipse_script/`:

```bash
dotnet test USZ_ARTEMIS.Offline.sln
```

- The full `USZ_ARTEMIS.sln` build and Eclipse integration testing are Windows-only and require Visual Studio, .NET Framework 4.8 targeting support, and the local proprietary ESAPI assemblies. State explicitly when those checks could not be run.
- Preserve public namespaces, assembly names, and ESAPI-facing signatures unless a coordinated deployment change is explicitly requested.
- Treat `Script.cs` clinical-mode behavior, application paths, process launches, and Published Scripts deployment as safety-sensitive. Never replace local configuration with hard-coded deployment paths.
