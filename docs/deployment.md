# Deployment

## Python Executable

Build the executable on Windows with Python 3.13 (x64), from the project virtual environment.
`constraints-dev.txt` pins PyInstaller and its dependencies, so every build uses the same toolchain:

```powershell
cd preprocessing
.venv\Scripts\python -m pip install -c constraints-dev.txt -e . pyinstaller
.venv\Scripts\python packaging/pyinstaller/generate_exe.py
```

Deploy `artemis_preprocessing.exe` and the local `.env` file to the approved server folder.
Set `REGISTRATION_LOG_FILE` in `.env` if registration results should be written to a shared log.

## Eclipse Launcher

Copy `preprocessing/eclipse_launcher/USZ_ARTEMIS_Preprocessing.cs` manually to the Varian Published Scripts folder.
Copy `USZ_ARTEMIS_Preprocessing.example.config` to `USZ_ARTEMIS_Preprocessing.local.config`
beside the deployed launcher script and set the executable path and working directory there.

## Full ESAPI Project

The production target is Varian ESAPI 19.0. Build
`eclipse_script/USZ_ARTEMIS.sln` against the ESAPI 19.0 assemblies in
`eclipse_script/ESAPI-19.0/` using Visual
Studio on the licensed Windows workstation.

Deploy the generated `USZ_ARTEMIS_v<version>.esapi.dll` to the Varian Published
Scripts folder, where `<version>` is `ArtemisVersion` in
`eclipse_script/USZ_ARTEMIS/Version.props`. Follow the [ESAPI 19.0 migration and validation notes](../eclipse_script/README.md),
including the local `CouchConfiguration` setting and verification of couch
geometry and HU values in Eclipse 19.0.

The portable Core logic is compiled directly into the plugin DLL, so the plugin
is the only ARTEMIS assembly to deploy. Earlier builds bundled a separate
`USZ_ARTEMIS.Core` assembly. When first deploying a build without it, remove any
`USZ_ARTEMIS.Core.dll` left in the Published Scripts folder and restart Eclipse
before validation.

Copy `USZ_ARTEMIS.AppPaths.example.json` beside the deployed ESAPI assembly and
rename it to `USZ_ARTEMIS.esapi.json`. This fixed name is independent of the
versioned DLL filename. Alternatively, set `USZ_ARTEMIS_APP_PATHS` to an
explicit configuration path. The build copies a source-local
`USZ_ARTEMIS.esapi.json` beside the output DLL when it is present.
