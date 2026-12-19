# Contributing to StreamTools

Thank you for your interest in contributing new modules and improvements to **StreamTools**! Please follow the guidelines below so your module compiles cleanly into `StreamTools.dll` and works seamlessly inside Streamer.bot.

---

## 1. Compatibility Requirements

* **Streamer.bot Compatibility:** All submitted code must compile and run cleanly with **Streamer.bot 1.0+**.
* **Target Framework & Language:** The project targets **`.NET Framework 4.8.1`** (`net481`) using **C# 7.3**. Do not introduce `.NET 5+` / `.NET Core` APIs or C# 8.0+ syntax (such as file-scoped namespaces, nullable reference types, `switch` expressions, or `using` declarations).
* **No Direct `CPH` Calls Inside Modules:** Modules inside `src/Modules/` are compiled into a standalone `.dll` and do not reference `CPH` directly. Interact with Streamer.bot through `ToolContext` (or expose clean static helper methods that `CPHInline.cs` can invoke).
* **Thread Safety & WPF:** UI views run on a dedicated STA WPF dispatcher thread so StreamTools never blocks Streamer.bot's UI. Keep disk I/O thread-safe, marshal background updates onto the view's `Dispatcher`, and avoid creating a new `System.Windows.Application` instance (Streamer.bot 1.0+ already hosts one).

---

## 2. Step-by-Step Contribution Workflow

### Step 1: Open a Feature Issue
Before writing code for a new module:
1. Open a new issue in the **Issues** tab on GitHub.
2. Describe what the new module will do, what data files (if any) it reads or writes, and any Streamer.bot triggers/actions it interacts with.
3. Apply the **`feature`** label to the issue.

### Step 2: Create a Branch
Create your working branch directly from the issue you opened:
* Click **Create a branch** in the right-hand sidebar of the GitHub issue page, **or**
* Create it locally using the `<issue-id>-your-branch-name` naming convention:
  ```bash
  git checkout -b 42-channel-point-stats
  ```

### Step 3: Build Your Module & Create `manifest.json`
Create a dedicated folder for your module under `src/Modules/<YourModuleName>/`:

```text
src/
└── Modules/
    └── YourModuleName/
        ├── manifest.json          <-- Required!
        ├── YourModuleNameModule.cs
        └── YourModuleNameView.cs
```

#### Creating `manifest.json` (Required)
Every module folder **must** include a `manifest.json` file. The build pipeline validates this file before compiling `StreamTools.dll` and embeds it into the assembly so the **About** tab displays your module's credits automatically.

Create `src/Modules/<YourModuleName>/manifest.json` with the following structure:

```json
{
  "name": "Your Module Name",
  "version": "1.0",
  "author": "YourGitHubOrTwitchUsername",
  "collaborators": [
    "Collaborator A",
    "Collaborator B"
  ],
  "description": "Optional short description shown in the module header.",
  "icon": "\uE74C"
}
```

| Field | Required | Description |
| :--- | :---: | :--- |
| `name` | **Yes** | Display name of the module (also used in the **About** tab and release notes). |
| `version` | **Yes** | Module version string (e.g., `"1.0"`). |
| `author` | **Yes** | Primary creator of the module. |
| `collaborators` | No | Array of contributor names (`[]` if none). |
| `description` | No | Optional short subtitle displayed under the module title in the header. |
| `icon` | No | Optional Segoe MDL2 Assets glyph shown in the navigation sidebar. |

#### Implementing `IToolModule`
Your module entry class must implement `StreamTools.Core.IToolModule` so `StreamToolsHost` discovers and registers its sidebar item automatically at runtime:

```csharp
using System.Windows;
using StreamTools.Core;

namespace StreamTools.Modules.YourModuleName
{
    public sealed class YourModuleNameModule : IToolModule
    {
        public ModuleManifest Manifest { get; } = ModuleManifest.LoadFor(typeof(YourModuleNameModule));
        public string Title => Manifest.Name ?? "Your Module Name";
        public FrameworkElement CreateView(ToolContext context) => new YourModuleNameView(context);
    }
}
```

*(Note: If you use a custom namespace that differs from `StreamTools.Modules.<FolderName>`, pass your folder name explicitly: `ModuleManifest.LoadFor(typeof(YourModuleNameModule), "YourModuleName")`.)*

#### Using the Theme Engine & UI Helpers
StreamTools ships a built-in Fluent WPF theme engine under `StreamTools.Core.Theming` modeled after Streamer.bot 1.0+ (Dark, Light, and Auto-detect):

* **Standard controls are themed automatically:** `Button`, `TextBox`, `ComboBox`, `CheckBox`, `TabControl`, `DataGrid`, `ListBox`, `DatePicker`, and `ScrollBar` inherit the active Streamer.bot-style theme automatically inside `StreamToolsWindow` and any `ThemedWindow`.
* **Use `UiFactory` for consistent layout & controls:** `UiFactory.Card(...)`, `UiFactory.KpiCard(...)`, `UiFactory.PrimaryButton(...)`, `UiFactory.SecondaryButton(...)`, `UiFactory.DangerButton(...)`, `UiFactory.CreateDataGrid()`, `UiFactory.StatusText(...)`, and `UiFactory.SetStatus(...)`.
* **Use `ThemeKeys` for custom elements:** Reference brushes dynamically (`element.SetResourceReference(Border.BackgroundProperty, ThemeKeys.CardBackgroundBrush)`) instead of hardcoding colors so live Dark/Light switching updates your view immediately.
* **Modal windows & prompts:** Inherit from `ThemedWindow` for custom dialogs and use `ThemedDialogs.ShowConfirm` / `ShowInfo` / `ShowError` instead of `MessageBox`.
* **Registering a custom theme:** Implement `IThemeProvider` (or instantiate `CustomThemeProvider` with a `ThemePalette`) and call `StreamToolsHost.Theme.RegisterTheme(provider)` (or `ThemeEngine.Instance.RegisterTheme(provider)`). It will appear automatically in the sidebar **Appearance** selector.

### Step 4: Test Locally
1. Run `dotnet build src/StreamTools.csproj -c Release` (or run `./scripts/build-release.ps1`) to verify that your `manifest.json` passes validation and `StreamTools.dll` builds without errors.
2. Copy the built `StreamTools.dll` into your Streamer.bot `dlls` folder, ensure it is referenced under **Settings → C# Compile Settings → Common References**, and verify your module loads and functions inside Streamer.bot.

### Step 5: Open a Pull Request
1. Push your `<issue-id>-your-branch-name` branch to GitHub.
2. Open a **Pull Request** targeting `main` and link your issue in the description (e.g., `Closes #42`).
3. Every new module integration will be reviewed and analyzed by **@HitmanptZ** before merging into `main` and publishing a new `StreamTools.dll` release.