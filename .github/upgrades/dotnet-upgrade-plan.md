# .NET 10 マルチターゲット対応計画

## Execution Steps

Execute steps below sequentially one by one in the order they are listed.

1. Validate that the .NET 10 SDK is installed.
2. Ensure that the SDK version specified in `global.json` is compatible with .NET 10.
3. Upgrade `TSpread\TSpread.csproj` to SDK style and build both targets.
4. Upgrade `TSpread.Tests\TSpread.Tests.csproj` to SDK style and build both targets.

## Settings

### Excluded projects

None.

### Project upgrade details

#### TSpread\TSpread.csproj modifications

- Target frameworks should be changed from `net48` to `net10.0-windows;net48`.
- Convert to SDK style and enable Windows Forms. Preserve the existing assembly metadata and component designer metadata.

#### TSpread.Tests\TSpread.Tests.csproj modifications

- Target frameworks should be changed from `net48` to `net10.0-windows;net48`.
- Convert to SDK style and enable Windows Forms. Preserve the WinExe output, C# 7.3 setting, and project reference. The project is a WinForms executable and was not discovered as an automated test project.