# Thunderstore release package

This folder contains the Thunderstore package manifest. Build a fully installable ZIP from the repository root after the Unity AssetBundle and patched Release DLL are ready:

```powershell
.\\tools\\package-thunderstore.ps1 -Version 0.4.0
```

The packager validates all six required WAV files, generates a 256×256 icon from the tracked character preview, and creates `dist/bloodyblad3-GanvestCompany-0.4.0.zip` with the expected `BepInEx/plugins/GanvestCompany` layout.
