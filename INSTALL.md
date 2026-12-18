1. **Download the release files:** Download `StreamTools.dll` and `raid-incoming_raid-ended.sb` (or `stream-tools.sb` if you do not want Raid Stats). Also download `auto-shoutout.sb` if you want automatic shoutouts.
2. **Copy `StreamTools.dll` into Streamer.bot:** Place `StreamTools.dll` inside `<Streamer.bot Folder>\dlls\` (create the `dlls` folder if it does not exist). If Windows blocks the file, right-click it → **Properties** → check **Unblock** → **Apply**.
3. **Add `StreamTools.dll` to Common References:** In Streamer.bot, go to **Settings → C# Compile Settings → Common References** and add `StreamTools.dll`.
4. **Import the `.sb` action file(s):** Click **Import** in Streamer.bot's top toolbar, drag and drop `raid-incoming_raid-ended.sb` (or `stream-tools.sb`), and click **Import**. Repeat for `auto-shoutout.sb` if using Auto Shoutouts.
5. **Launch StreamTool:** Trigger or test the **Stream Tools** action (or bind it to a hotkey / Stream Deck button).

> **Action Paywall:** Add **Core → C# → Execute C# Method** (targeting **Stream Tools → `CheckPaywall`**) as the first sub-action of any action you want gated.
>
> For full setup instructions and troubleshooting, see the [Installation Guide](https://hitmanptz.github.io/StreamerBot-StreamTools/installation.html).
