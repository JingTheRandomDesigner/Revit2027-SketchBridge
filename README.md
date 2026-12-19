# SketchBridge for Revit 2027

SketchBridge connects GitHub Copilot in VS Code to an open Revit project through the Model Context Protocol (MCP). It exposes four operations through a local C# add-in. You can inspect a model, create a native wall, change its height and generate a four-volume house from a predefined layout.

**Experimental Windows prototype.** The code compiles against the Revit 2027 API and passes simulated MCP tests. The Windows connection and modelling operations still need testing in desktop Revit. Use an empty test project. The binaries are unsigned.

## First experiment

After installation, try this prompt in a local Copilot agent session.

> Inspect the active test project. If it has no walls or floors, create a 6,000 mm wall with a height of 3,000 mm and a target thickness of 200 mm. After I confirm in Revit, read back the element ID and actual dimensions.

Change the height to 3,600 mm and check whether the wall retains its ID. The [example prompts](PROMPTS.md) also cover a separate house study with adjustable west pavilion width and tower projection. The house uses a fixed geometric template.

The tool works independently of Dynamo and Autodesk Assistant. Each model change requires confirmation inside Revit.

## 1. Install on Windows

Use the full desktop edition of Revit 2027, a current Windows VS Code installation with GitHub Copilot enabled, and the Microsoft .NET 10 x64 runtime. Use the same Windows account and normal privileges for both applications. Use a local agent session. WSL, remote workspaces and cloud agents cannot reach this Windows pipe.

1. Choose **Code → Download ZIP** on GitHub. Extract the entire ZIP into a permanent, writable folder. Open the folder containing this README in VS Code. A terminal opened there should show the bin, Addin and Relay subfolders when you run `dir`.
2. Review the included C# source and unsigned binaries. Only use this prototype if you trust it and your organisation permits local add-ins. For a source build, see below.
3. Close all Revit windows. Open Terminal > New Terminal in VS Code. Run these commands in PowerShell.

```powershell
dotnet --list-runtimes
dotnet .\bin\SketchMcp.dll --install
```

Look for Microsoft.NETCore.App 10.x. If missing, use the [.NET 10 Windows x64 runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Restart VS Code after runtime installation.

The install command copies the add-in into the current user's Revit add-ins folder under %APPDATA%\Autodesk\Revit\Addins\2027\SketchBridge2027, creates SketchBridge2027.addin beside that folder, and creates a workspace .mcp.json pointing to the extracted relay. There is no global Copilot configuration change. Leave the folder in place. Close Revit and remove before moving or upgrading. A second installation replaces this prototype's registered DLL.

## 2. Establish the connection

1. Launch Revit. Review its add-in loading prompt. The command is unsigned. If policy blocks it, consult your administrator. Do not disable application safeguards.
2. Start a new non-workshared project from a metric architectural template. Use a level at elevation zero if available. Open a default 3D view, exit any editing mode, and keep that project active.
3. Choose Add-Ins > External Tools > Sketch Bridge - Enable or Disable and review the project name. Confirm to enable. Use only one active bridge on the machine.
4. In the extracted folder's terminal, run the following read-only check.

```powershell
dotnet .\bin\SketchMcp.dll --check
```

A successful response contains "ok":true, the project title, levels and element counts. Confirm the title. The wall and slab counts must both be zero for creation. The command never sends model data to Copilot.

5. Open a new GitHub Copilot agent session in the same local VS Code folder. Review the generated .mcp.json. Allow the server and its tools in your trusted workspace. Submit the prompts in [PROMPTS.md](PROMPTS.md). Inspect Revit for confirmation dialogs after each write request.

## 3. What the tools do

| Tool | Behaviour |
|---|---|
| inspect_model | Reads the current project's title, level names and elevations, counts, and up to 25 walls with IDs and measurements. |
| create_wall | Creates one straight wall from the internal origin along positive X, at project elevation 0. Uses the closest available Basic Wall thickness within 80–400 mm. |
| set_test_height | Changes the single test wall made during the current activation. Requires the wall ID, the original project and a single wall. |
| create_sketch_shell | Builds the four volumes described below. This is a separate test. Use a fresh project. |

All dimensions are millimetres. Each write requires a Yes in Revit and uses a named transaction. Inspect after each operation. Use Revit Undo to reverse the last operation. The add-in never saves the project. It has no delete, general-purpose code execution, export, or internet tools. Other tools available to a coding agent may have their own permissions.

## 4. Sketch interpretation

The house is an approximate study of a single perspective drawing. The agent picks values for two inputs. C# defines the remaining geometry. The software cannot infer a new design directly from an arbitrary picture.

| Volume | Default X range | Y range | Floor top | Cap top |
|---|---:|---:|---:|---:|
| Elevated west pavilion | 0–5950 | 1500–7500 | 2400 | 6600 |
| Projecting tower | 6000–10500 | 0–6000 | 3600 | 9600 |
| Recessed entrance | 6000–10500 | 1500–6000 | 0 | 3600 |
| East wing | 10550–14000 | 1500–7500 | 0 | 4800 |

The front faces negative Y. Width changes shift the other volumes horizontally. Projection changes move the front of the tower with its rear fixed. The west pavilion and east wing have 50 mm separation from the centre to reduce automatic joins. Each volume has its own perimeter. This leaves separating walls and no resolved interior circulation. The tower floor also caps the entrance. The seven slabs include three roof stand-ins of category Floors. The script selects eligible template wall and floor types close to 200 mm. Nine rectangular cuts stand in for windows or doors. Six supports use the first available architectural column type by element ID, if compatible. Check their sizes, constraints and any warnings. No glazing, cladding, interior design, planted roofs or structural analysis is included.

## 5. Troubleshooting

| Observation | Action |
|---|---|
| Command missing in Revit | Check that the current user installed the correct version and allowed it to load. Check Revit's Add-Ins Manager and the per-user manifest. Restart Revit after installation. |
| No connection | Enable the command once and keep Revit idle. Match Windows user and privilege level. Check for another Revit instance with the bridge enabled. |
| Incorrect project | Toggle off, switch to the intended project, then toggle on. Closing or changing documents does not transfer authority. |
| Check succeeds but Copilot cannot see the tools | Verify .mcp.json in the open folder root. Restart the local chat or reload VS Code. Check workspace trust, tool selection and organisational MCP policy. Older clients can use MCP: Add Server with command dotnet and the full path to SketchMcp.dll as the only argument. Avoid duplicate server entries. |
| A call appears stuck | Return to Revit. Complete or cancel the current command. Respond to the confirmation dialog promptly. Requests expire before writing after 85 seconds. Inspect before any retry if the client timed out. |
| House creation refused | Use another fresh architectural project with suitable Basic Wall and non-foundation floor types. Load an architectural column type before building if supports are required. |

## 6. Stop or remove

Use the same External Tools command to disable the session. After closing Revit, remove the registration in PowerShell from this folder.

```powershell
dotnet .\bin\SketchMcp.dll --remove
```

The remover deletes this add-in's registration, DLL and matching generated config. It leaves any edited config for manual review. Revit projects remain intact.

## Implementation and verification

The Copilot client launches a .NET 10 stdio MCP relay. A Windows named pipe restricted to the current user connects it to a Revit ExternalEvent handler. Only the activated project is eligible. Other processes with the same user account can request the exposed reads while enabled. Treat document and type names as data. Copilot may transmit tool results to its model provider. Use a disposable project without confidential content.

The release was compiled with the .NET 10 SDK against 2027.0.0 Revit API references distributed via Nice3point on NuGet. No Autodesk API DLLs are redistributed. The Revit host supplies them. The included tests check manifest XML, negotiation, tool discovery, input validation and simulated requests. They do not test actual Windows pipe transport, desktop Revit, geometry or the VS Code interface. Use the live acceptance checks in [PROMPTS.md](PROMPTS.md).

To rebuild from source with the .NET 10 SDK on Windows, close Revit and stop the MCP session. Run from this folder. For a custom Revit location, append -p:RevitDir="D:\Your Revit Folder" to the Addin build.

```powershell
dotnet build .\Relay\Relay.csproj -c Release -o .\bin
dotnet build .\Addin\Addin.csproj -c Release -o .\bin
dotnet .\bin\SketchMcp.dll --install
```

Optional tests require the .NET 10 SDK and Python 3.

```powershell
dotnet build .\tests\Mock.csproj -c Release
python .\tests\test.py
```

Source guide: Tools.cs defines the four schemas and validates both ends. Addin/Bridge.cs handles activation and event dispatch. Addin/Model.cs contains the geometry and transactions. Relay/Program.cs handles JSON-RPC. Relay/Transport.cs handles local communication. Relay/Setup.cs creates the manifest and workspace configuration.

## Documentation

- [Autodesk Revit 2027 and .NET 10](https://help.autodesk.com/cloudhelp/2027/ENU/Revit-WhatsNew/files/GUID-8D7A4715-EAF8-4BD1-BE78-061F900D0BCE.htm)
- [Microsoft Copilot MCP configuration](https://code.visualstudio.com/docs/agents/reference/mcp-configuration)
- [Autodesk's separate Public MCP tool catalogue](https://help.autodesk.com/cloudhelp/ENU/ADSKMCP-RevitMcp/files/revitmcp_tools.html)
