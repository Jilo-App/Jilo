# Release notes

[Jilo](README.md) · [Install](README.md#install) · [GitHub Releases](https://github.com/Jilo-App/jilo/releases)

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
