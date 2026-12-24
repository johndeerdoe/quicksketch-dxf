# QuickSketch DXF

A small, portable Windows app for drawing DXF files fast. If you know the sketch mode in a parametric CAD program, it will feel familiar: draw roughly, type sizes, add dimensions and constraints.

![QuickSketch](docs/screenshot.png)

- One small .exe. No installer, no account, no internet connection.
- Built for Windows 10 and 11, using the .NET Framework that is already part of Windows.
- Light on memory, and the toolbar shrinks to fit small screens.

**This is a beta.** Check your dimensions before you cut material. It has been tested on Windows 11; reports from Windows 10 and from different CAM programs are very welcome.

## Get it

Download `QuickSketch.exe` from the [Releases page](https://github.com/johndeerdoe/quicksketch-dxf/releases) and run it.

The app isn't code-signed, so Windows may show an "unknown publisher" warning. If you're happy to run it, choose **More info > Run anyway**. You can also build it yourself, see below.

## What it does

- **Draw:** lines, tangent arcs, rectangles, circles, ovals, arcs, slots, polygons, points, construction lines
- **Type sizes while drawing:** `50`, `25.4/2`, `1 1/2`, `3/8"`, `10mm`. Tab moves to the next box, Enter accepts
- **Dimensions that drive the shape:** double-click one to change it
- **Constraints:** horizontal/vertical, coincident, tangent, equal, parallel, perpendicular, midpoint, concentric, symmetry, lock
- **Edit:** trim, offset, fillet, mirror, copy and paste, undo and redo
- **Millimetres or inches**
- **Open ends** show as hollow dots, handy for laser and plasma cutting

Press **F1** in the app for all the shortcuts.

## Files

- **.dxf** holds the shapes only (AutoCAD 2000 format: lines, arcs, circles, ovals, points). Ovals are saved as true ellipses, which a few older cutting programs can't read. Construction lines are left out.
- **.qsk** is an editable sketch that keeps dimensions and constraints. Use Ctrl+Shift+S to save one.

When opening other DXFs, splines and partial ellipses become short line segments. Text and blocks are skipped.

## Build it

Run `build.bat`. It uses the C# compiler that ships with Windows, so there is nothing to install.

---

Free to use and change under the [MIT license](LICENSE).

Not affiliated with or endorsed by Autodesk.
