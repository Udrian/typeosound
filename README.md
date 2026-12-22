# TypeOSound

TypeOSound is a TypeO sound module scaffold. It does not yet implement audio playback.
It contains the runtime, editor and test projects and depends on TypeOCore,
TypeOTK and TypeD (editor only).

Initialize the TypeR submodule, then run `create_project_files.bat` on Windows
or `create_project_files.sh` on Unix to generate the solution and projects.
Run `dotnet test TypeOSoundTest` from this directory to execute the tests.

The module must be published with a version tag before it can be installed from
the TypeR module registry.
