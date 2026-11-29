# Archive Explorer @VERSION@ — capsule kit

Everything needed to read your capsule when nothing on the internet is left.

## 1. Try a ready-made build

`builds/<your system>/` holds the program (`osx-arm64` for Apple Silicon Macs, `osx-x64` for Intel Macs,
`win-x64`, `linux-x64`, `linux-arm64`). Copy it out, start it and choose your capsule folder. It needs nothing else.
The builds are not signed with a developer certificate, so your system may ask you to allow the program.

## 2. Or build it again, offline

You need two tools, which are **not** in this kit. These versions built it:

- .NET SDK @DOTNET@ (any newer 10.x should work)
- Node.js @NODE@ with npm @NPM@

On macOS or Linux:

```sh
./rebuild.sh osx-arm64            # or osx-x64, linux-x64, linux-arm64, win-x64
```

On Windows (PowerShell), from the kit folder, in a copy of it:

```powershell
npm ci --offline --no-audit --no-fund --prefix source/src/web --cache "$PWD/npm-cache" --registry=https://registry.npmjs.org/
dotnet publish source/src/Explorer -c Release -r win-x64 -o rebuilt -p:RestoreSources="$PWD/nuget"
```

Only the packages in `nuget/` and `npm-cache/` are used.

## 3. If even that fails

The chats in your capsule are plain JSON files, described in the capsule's `FORMAT.md`, and your original Facebook
downloads are in `originals/`. `source/` is the complete source code.

## What can go wrong in the future

Old builds may stop running on new systems, and matching versions of the .NET SDK and Node.js may become hard to
get. Keeping copies of their installers next to your capsule protects against the second.
