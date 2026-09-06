# Requirements: ED Surface Mining Scanner

## Goal
A WinForms application that reads Elite Dangerous status data for surface scanning, including circle coverage tracking and POI management.

## Data Sources
- Primary source: `Status.json` in the Elite Dangerous save directory.
- Fallback source: `Journal*.log` in the same directory when information is missing in `Status.json`.
- File changes should be detected automatically (with debounce logic) so the UI updates continuously.

## Game Data to Track
- Current planet/body.
- Current position on the planet:
  - Latitude
  - Longitude
- Planet radius.
- Vehicle state:
  - Ship
  - SRV/Rhino
  - `OnFoot` must be treated as SRV/Rhino.

## Circle Definition and Scan Coverage
- User can define the center of a circle.
- Default radius: 6.5 km.
- Two center modes:
  - Use current position.
  - Manual latitude/longitude input.
- Optional test setup: predefined start circle (`-52.527431, -173.698532, 6.5`).
- If a circle is already active, changing the radius must immediately resize the active circle and existing covered area should be preserved (recalculated from stored samples, no complete coverage reset).

## Coverage Logic
- Coverage is tracked only while in SRV/Rhino state.
- Each position sample uses a 2 km scan radius.
- Coverage progress must be shown as a percentage.
- A visual map overlay must show covered vs. uncovered area.

## Map Display
- Display the active circle and current position.
- Display current latitude/longitude on the map.
- Display distance from current position to the circle center.
- Distance calculation must use the planet radius (radius in Status.json is in meters, displayed distance in km).

## POI Functionality
- A POI contains:
  - Name
  - Planet name
  - Latitude
  - Longitude
- Show a POI list in the UI.
- Add POIs by:
  - Current location.
  - Distance + bearing from current location.
- POI name is required.
- Add buttons must be disabled when the name field is empty.
- Manage POIs via context menu:
  - Rename (simple input dialog)
  - Remove

## POI Planet Filtering
- Ignore POIs from different planets.
- For map display and relevant imports, only consider POIs for the current planet.

## POI Clipboard Import/Export
- Export and import POIs as CSV (tab-separated) through the clipboard.
- Required format:
  - `POI name\tPlanet name\tLatitude\tLongitude`
- Import must robustly skip invalid lines and provide feedback. Input should accept tab and semikolon as delimiter

## UI/Behavior
- Continuous updates without manual refresh steps.
- Robust handling of missing/locked/temporarily incomplete files.
- Keep last known values when individual fields are temporarily unavailable.
