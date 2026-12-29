# Comfort Plumbing for Revit 2026

Adds a **Plumbing** panel to the COMFORT tab.

## Get it and install it

1. Run **COMFORT PLUMBING SYNC.bat** from your desktop and choose **1**. A copy is in the `Sync` folder.
2. In the I: drive COMFORT PLUMBING folder, double-click **INSTALL COMFORT PLUMBING.bat**.
3. Restart Revit 2026. If it asks about an unsigned add-in named Comfort Plumbing, choose **Always Load**.

Run the installer again after each pull that brings a new version. It installs only for the person who runs it.

## GAS LENGTHS

Open a sheet and push **GAS LENGTHS**. Choose the fitting allowance and the meter end for each system, then **Create chart**.

- **What is counted:** every pipe and flex pipe in the model whose System Type is `P-NAT GAS`. Linked models, demolished pipe and secondary design options are left out.
- **Runs:** a run is the pipe between tees, taps, size changes or ends. It continues through elbows, couplings and valves.
- **Lengths:** the length Revit reports for each pipe, shown to the nearest inch. Fittings have no length of their own; the allowance covers them. Totals are added before rounding, so they can differ from the rounded rows by an inch or so.
- **Meter:** not modeled, so the tool suggests the largest open pipe end. Pick another end if that is wrong. The model remembers your pick, and `METER` is written on the plan at that end.
- **Longest run:** from the meter end to the farthest appliance or pipe end. Its runs are marked `*`.
- **Not connected:** a gap in the piping splits it, often into a separate system name such as G 2.
- **Updating:** push the button again after the piping changes. The chart does not update by itself. It keeps its position, and only text and lines made by this tool are replaced.
- **Other sheets:** each sheet has its own chart. Run numbers can change when piping changes, so update every sheet that has one.
- **Text style:** change the `COMFORT GAS LENGTHS` text type to change the size or font. The chart spacing follows the text size.

## Changing the code

Source is in `src`. After each change is pushed, GitHub tests it, builds it and saves `bin/Comfort.Plumbing.dll`. To build on a computer with Revit 2026 and the .NET 8 SDK: `dotnet build src/Comfort.Plumbing.csproj -c Release`.
