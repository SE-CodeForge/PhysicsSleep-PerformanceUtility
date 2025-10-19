# PhysicsPerformanceUtility — Performance Utility (Torch Plugin)

A small Torch plugin to reduce server CPU usage by detecting and managing idle physics grids in Space Engineers. It provides configurable thresholds and intervals to allow sleeping of inactive grids while keeping critical activity responsive.

## Features
\- Detect idle physics grids by linear and angular velocity thresholds.  
\- Configurable check interval and thresholds.  
\- Adjustable limits to reduce per\-tick work for large worlds.  
\- Optional debug logging for troubleshooting.

## Requirements
\- Torch mod loader for Space Engineers (compatible Torch version depends on your build).  
\- .NET runtime corresponding to the server build.  
\- Place the compiled plugin assembly into your server's `Plugins` folder.

## Installation
1. Build the plugin or obtain the `PhysicsPerformanceUtility.dll`.
2. Copy the DLL to your Torch server `Plugins` directory.
3. Create or edit the plugin configuration (see example below) at the same location as the DLL or in your Torch config folder.
4. Restart the server (or use Torch's plugin reload if supported).

## Commands
The plugin exposes commands under the `!ppu cmd` category:

\- `!ppu cmd help`  
Shows command help.

\- `!ppu cmd info`  
Prints the current configuration settings (enabled state, etc.).

\- `!ppu cmd enable`  
Enables the plugin and persists the configuration if possible.

\- `!ppu cmd disable`  
Disables the plugin and persists the configuration if possible.

\- `!ppu cmd subcmd <name> <value>`  
Placeholder for setting custom options at runtime.

## Example configuration
Place a JSON file named `PhysicsPerformanceUtility.config.json` next to the plugin assembly or in your Torch config folder.

```json
{
  "Enabled": true,
  "CheckIntervalSeconds": 5,
  "IdleVelocityThreshold": 0.05,
  "IdleAngularVelocityThreshold": 0.02,
  "MinSleepTimeSeconds": 30,
  "MaxEntitiesPerTick": 100,
  "DebugLogging": false
}
