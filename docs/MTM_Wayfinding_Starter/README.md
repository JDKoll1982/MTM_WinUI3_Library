# MTM • Factory Wayfinding starter

**Start here.** Extract the single MTM_Wayfinding_Starter directory into the root of your local MTM_WinUI3_Library checkout. Keep that folder intact while implementing. The ZIP contains design material and a partial .NET starter, with no changes pushed to GitHub.

![Walking directions concept](mockups/route.png)

## Try the employee experience

Open [mockups/index.html](mockups/index.html) directly in Edge. Search for **Rack A-12**, open it, choose **Take me there**, then **Receiving dock**. The approved graph yields 60 m east and 40 m north. Choose **Map editor → Close south link → Preview employee map** and repeat. The path now runs 140 m through East gate. Change location to try a simulated GPS ring, approximate beacon or forgotten location. Clear resets the selection while retaining the starting point. Refresh resets the entire simulation.

The seven PNGs are independent design views. The HTML embeds its own fictional map snapshot. Editing JSON does not refresh that snapshot. QR, GNSS and BLE actions are simulations. Editor interactions preview layers and closures only. No real site, personnel data, radio access or server is needed.

## Start with your coding agent

Open the repository root in VS Code. Paste [START-HERE.md](START-HERE.md) into agent chat. It covers the first milestone only. Continue with [the ordered backlog](docs/Delivery.md). The four skills become discoverable at repository level after staging. Each also works as a manual instruction file.

## Manual setup from repository root

Use Python 3.10+ and a .NET 10 Windows x64 development environment. The Python tooling is for development only. Install packages from an approved feed or local wheel cache. Runtime wayfinding must never require Python or connectivity.

```powershell
$kit = '.\MTM_Wayfinding_Starter'
python -m pip install -r "$kit/scripts/requirements.txt"
python "$kit/tests/check.py"
python "$kit/tests/beacons.py"
python "$kit/scripts/validate.py" "$kit/maps/demo/map.json" F1 dock rack
python "$kit/scripts/stage.py" .
```

Inspect PLAN. If any target exists, compare and merge manually. Apply only on a working branch. The script creates new files exclusively. A filesystem error mid-copy may leave partial additions. Inspect git status and retain unrelated work.

```powershell
python "$kit/scripts/stage.py" . --apply
& "$kit/scripts/Test-Wayfinding.ps1"
```

The script tests the Core starter, builds the WinUI assembly and runs the demo CLI. Restore may need a feed. Once the separate build passes, register the four projects with the existing solution.

```powershell
$sln = 'MTM_WinUI3_Library.Workflow_Screenshots.slnx'
$name = 'MTM_WinUI3_Library.Factory_Wayfinding'
foreach ($suffix in @('.Core', '', '.Cli', '.Tests')) {
    $project = "$name$suffix"
    dotnet sln $sln add "$project/$project.csproj"
    if ($LASTEXITCODE) { throw "Failed to register $project" }
}
dotnet sln $sln list
dotnet build $sln -p:Platform=x64
dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests -p:Platform=x64
```

Check the solution diff for x64 mappings. Merge [the README fragment](docs/Host.md) only for features actually implemented. Staging copies projects, test fixture, maps and skills. It leaves the existing solution and README untouched. Move durable docs and scripts per the final checklist before removing starter material.

## What is ready

| Area | Included | Remaining |
|---|---|---|
| Core | Demo JSON projection, local ranking, Dijkstra, two-point transform, source preference and expiry | Full map store, schema parity, error types, turn generation, benchmarks |
| WinUI | x64 project and DI extension | Map control, page, editor, providers and native testing |
| Tools | Validation, CSV draft import, node route inspection, restricted-source check, .NET demo search/walk | Production CLI and CI integration |
| Tests | Python fixtures, JavaScript state test, browser scenario, xUnit starter | Windows execution, hardware, DPI, offline and field review |

## Reading order

1. [Original specification](docs/Original-spec.md) and [acceptance matrix](docs/Delivery.md).
2. [Repository findings and sources](docs/Research.md) and [architectural decisions](docs/Architecture.md).
3. [Positioning contract](docs/Positioning.md), [map authoring](docs/Maps.md), [screen behavior](docs/UX.md).
4. [Host wiring](docs/Host.md) and [verification guide](docs/Verification.md).
