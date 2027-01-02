# Release notes

[Jilo](README.md) · [Install](README.md#install) · [GitHub Releases](https://github.com/Jilo-App/jilo/releases)

## 0.1.4-dev · Named groups and What's new · 2027-01-02

Give a group a name and fold it into one row. Lock or hide several layers with one drag, and read what changed in your version without leaving Jilo.

With 0.1.1-dev or later installed, choose **Update available** in the title bar. From 0.1.0-dev, run `Jilo-Setup-0.1.4-dev.exe` once. The installer needs no administrator rights, includes .NET Desktop Runtime 10.0.16 and is not signed, so Windows SmartScreen may warn you.

### New

- **A row for every group.** It stands above its layers. Click it to select the whole group, drag it to move the group forward or back, and fold it with the arrow. Its lock and eye act on every layer inside.
- **Names of groups.** Double-click the row or press **F2**. Until then a group is called **Group 1**, **Group 2** and so on. The name is saved in the project.
- **Lock and hide with one drag.** Press a lock or an eye, hold the button and drag over other rows. Each of them gets what the first one got, and one **Ctrl+Z** takes it all back.
- **What's new.** Click the version at the bottom left of the Home page, or choose **Help → What's new** in the main menu. The notes are in English in both languages of the editor.

To try the first one, open the **Restaurant** example, go to **Hall audio**, select the volume controls and press **Ctrl+G**.

### Better

- **Selected rows** that stand together join into one block, and the layers of a selected group are paler than its row.
- **Moving every layer of a large screen** takes about half the time: 23 ms a step instead of 40 with 1,000 layers.
- **AI agents** can name a group through the [MCP server](desktop/Mcp/README.ru.md).

### Before you rely on it

The `.jilo` format may still change, so keep copies of projects that matter. Projects run inside the editor only. Jilo 0.1.3-dev opens a project with named groups and keeps the names when it saves, though it does not show them.

**Checked.** The core and the editor passed 3,662 checks on the code of this release, and the same core passed them on GitHub for Windows and Linux.

Switching between screens of 1,000 layers became slower: 13–15 ms in the median instead of 10.

Still open: the list of layers with a physical mouse in the Jilo window, a second monitor, 150% scaling, a clean Windows without .NET, and the update from an installed 0.1.3-dev.

## 0.1.3-dev · Key object, canvas menu and touchpad · 2027-01-01

Line up a row by the one layer that must not move. Right-click the canvas for the commands you need there, and move around it with two fingers.

With 0.1.1-dev or 0.1.2-dev installed, choose **Update available** in the title bar. From 0.1.0-dev, run `Jilo-Setup-0.1.3-dev.exe` once. The installer needs no administrator rights, includes .NET Desktop Runtime 10.0.16 and is not signed, so Windows SmartScreen may warn you.

### New

- **Key object.** Select several layers and **Alt+click** the one in the right place. It gets a thick frame and stays, while alignment, gaps and equal sizes follow it. **Settings → Canvas → Click sets the key object** does it with a plain click.
- **Menu on the canvas.** In Design, right-click a layer or a screen. **Select layer** lists everything under the mouse, covered layers too, and **Paste here** puts the copy where you clicked.
- **Screens** can be duplicated, deleted and dragged into another order. A deleted screen takes the links that lead to it along, and **Ctrl+Z** brings everything back in one step.
- **Touchpad.** Slide two fingers to move the canvas, pinch to zoom at the pointer. The mouse wheel zooms as before. This needs a precision touchpad.

To try the first one, open the **Restaurant** example, go to **Hall audio**, select the four sound sources, **Alt+click** one of them and choose an alignment.

### Better

- **The selection frame** takes every layer it touches. Before, it had to cover a layer whole. A card behind other layers joins them only when the frame covers all of it.
- **Names** are typed in the lists: double-click a layer or a screen, or press **F2**.
- **Hold Alt over a layer**, and a second arrow under the pointer says that a drag will copy it.
- **Backspace** deletes, as **Delete** does, and the list scrolls to the layer you select on the canvas.
- **Same size** always takes the size of the layer you selected first.
- **Settings**, the grid and the outline view keep a change made by a screen reader or another assistive program.
- **AI agents** can delete, duplicate and reorder screens and arrange layers by a key object through the [MCP server](desktop/Mcp/README.ru.md).

### Before you rely on it

The `.jilo` format may still change, so keep copies of projects that matter. Projects run inside the editor only.

**Checked.** The core and the editor passed 3,558 checks on the code of this release, and the same core passed them on GitHub for Windows, Linux and macOS.

Still open: the canvas menu, the selection frame and the copy pointer with a physical mouse, touchpads in the Jilo window, a second monitor, 150% scaling, a clean Windows without .NET, and the update from an installed 0.1.2-dev.

## 0.1.2-dev · Rotate, search and workspaces · 2026-12-31

Turn a volume row into a fader with two clicks. Find a layer by name, and keep a panel layout for each way you work.

With 0.1.1-dev installed, choose **Update available** in the title bar. From 0.1.0-dev, run `Jilo-Setup-0.1.2-dev.exe` once. The installer needs no administrator rights, includes .NET Desktop Runtime 10.0.16 and is not signed, so Windows SmartScreen may warn you.

### New

- **Rotate and flip.** Three buttons beside **Rotation** in the inspector turn the selection 90° to the right or flip it. **Shift+H** swaps left and right, **Shift+V** swaps top and bottom. Several layers turn as one piece, and every text stays level.
- **Find a screen or a layer.** Press **Ctrl+F** or click the magnifier beside **Screens**. Click a heading to fold its list.
- **Workspaces.** **Window → Workspace** has **Essentials**, **Compact** and the layouts you save yourself. **Ctrl+Alt+0** returns the current one to its saved state. The commands that detach a panel left the menu: drag the panel by its dots, or find the command with **Ctrl+K**.

To try the first one, open the **Restaurant** example, go to **Hall audio**, select **Quieter**, **Volume** and **Louder**, click **Rotate 90° right** and press **Shift+V**.

### Better

- **Scrolling** glides in every list and panel. A touchpad scrolled ten times too fast, and that is fixed.
- **Tooltips** show the name of a tool and its key. Descriptions are under **Settings → General → Tool descriptions**.
- **Settings → Keys** opens about four times faster, and the shortcuts window three times.
- **Project tabs** start in the same place whether the left panel is open or closed.
- **A project packed in a ZIP** opens and saves as a copy. The package stays as it was.
- **AI agents** can rotate and flip with the new `turnLayers` operation of the [MCP server](desktop/Mcp/README.ru.md).

### Before you rely on it

The `.jilo` format may still change, so keep copies of projects that matter. Projects run inside the editor only.

**Checked.** The core and the editor passed 3,352 checks on the code of this release, and the same core passed them on GitHub for Windows, Linux and macOS.

Still open: scrolling and tooltips with a physical mouse and touchpad, a second monitor, a clean Windows without .NET, and the update from an installed 0.1.1-dev.

## 0.1.1-dev · Updates inside Jilo · 2026-12-30

Dev updates appear in the title bar. Choose **Update available** to download while you work and **Update and restart** when ready. Jilo checks the signed release description and the installer before it runs. [Release](https://github.com/Jilo-App/jilo/releases/tag/v0.1.1-dev)

## 0.1.0-dev · First installer · 2026-12-29

Draw the screens, connect the buttons and try the result on one canvas. [Release](https://github.com/Jilo-App/jilo/releases/tag/v0.1.0-dev)
