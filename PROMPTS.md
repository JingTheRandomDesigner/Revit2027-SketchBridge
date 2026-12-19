# First modelling session

Run each prompt separately in the local VS Code Copilot agent chat. Return to Revit to review each change. Revit must be idle, with the intended test project active.

### 1. Confirm the document

> Use sketch-revit to call inspect_model now. Report the actual project title, levels, wall count and slab count. Make no changes. Stop if the tool is unavailable.

### 2. Model a single wall

> In the same empty test project, call create_wall with length_mm 6000, height_mm 3000 and target_thickness_mm 200. After I confirm in Revit, call inspect_model again. Report the actual wall ID, type, length, height and thickness. Identify any difference from my request. Stop if the tool reports an error.

In Revit, open a 3D view and use Zoom to Fit. Select the wall and check its type and Unconnected Height. The template determines the actual thickness.

### 3. Test an edit

> Read the current wall ID using inspect_model. Call set_test_height for that wall with height_mm 3600. Read the wall again and compare the before and after values. Confirm whether the ID, length and thickness were preserved.

Expected result: one wall, same ID, 6000 mm long, 3600 mm high. Revit Undo should restore 3000 mm.

### 4. Try the sketch in a separate project

Disable the bridge, create another blank architectural project, and enable the bridge there. Optionally load an architectural column family. Use a new agent chat.

> Call inspect_model. If there are zero walls and zero slabs, use create_sketch_shell with west_width_mm 5950 and projection_mm 1500. After confirmation, inspect the result. Compare against 16 walls, 7 slabs and 9 openings. Report the actual architectural column count and any skipped work. Distinguish measured results from design assumptions.

Check the front-left perspective, the recessed ground floor and the unsupported areas. Review any Revit warnings. For a design variation, use a fresh project or undo the entire shell and verify the counts before changing projection_mm to 2200.
