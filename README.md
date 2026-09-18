# ED Surface Mining Scanner

## Usage

- Drop the Rhino close to the center of the surface mining location
- Set the center point of the search area at the current location
- Drive around and scan the location
- When you reach the outer circle adjust the circle radius to the distance to the location marker
- Create named POIs at the current location
- Create named POIs at a distance
  - Directly face the POI
  - Enter displayed distance in km
  - Enter displayed bearing
  - Create POI


## Building a standalone release

Publish a self-contained, single-file executable that runs without a .NET runtime installation:

```
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

The output `publish\ed-surface-mining-scanner.exe` can be copied and run on any Windows machine.
