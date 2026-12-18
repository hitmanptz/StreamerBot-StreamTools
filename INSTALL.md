1. **Download the release files:** Download `StreamTools.dll` and `stream-tools-full.sb`.
2. **Copy `StreamTools.dll` into Streamer.bot:** Place `StreamTools.dll` inside `<Streamer.bot Folder>\dlls\` (create the `dlls` folder if it does not exist). If Windows blocks the file, right-click it → **Properties** → check **Unblock** → **Apply**.
3. **Add `StreamTools.dll` to Common References:** In Streamer.bot, go to **Settings → C# Compile Settings → Common References** and add `StreamTools.dll`.
4. **Import `stream-tools-full.sb`:** Click **Import** in Streamer.bot's top toolbar, drag and drop `stream-tools-full.sb`, and click **Import**. This single import adds or updates all Streamer.bot actions supported by Stream Tools.
5. **Launch StreamTool:** Trigger or test the **Stream Tools** action (or bind it to a hotkey / Stream Deck button).

> **Action Paywall:** Add **Core → C# → Execute C# Method** (targeting **Stream Tools → `CheckPaywall`**) as the first sub-action of any action you want gated.
>
> **Earnings Tracker:** Create an action with **Core → C# → Execute C# Method** (targeting **Stream Tools → `RecordEarning`**) and attach your Twitch, Kick, YouTube, Streamlabs, StreamElements, Ko-fi, or Patreon monetization triggers.
>
> For full setup instructions, granular action imports, and troubleshooting, see the [Installation Guide](https://hitmanptz.github.io/StreamerBot-StreamTools/installation.html).
