# ED Surface Mining Scanner

## Building a standalone release

Publish a self-contained, single-file executable that runs without a .NET runtime installation:

```
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

The output `publish\ed-surface-mining-scanner.exe` can be copied and run on any Windows machine.
