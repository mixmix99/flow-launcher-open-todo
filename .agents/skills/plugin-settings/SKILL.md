---
name: plugin-settings
description: Settings of the OpenTodo Flow plugin - the Settings class stored by Flow, the WPF settings panel (SettingsView + SettingsViewModel) and its dark-mode rules, saving and reloading, the DPAPI-encrypted API token, and the Readme table. Use when adding or changing a setting, changing the settings panel, or when the panel looks wrong in a Flow theme or fails to load.
---

# Settings (OpenTodo plugin)

## Where a setting lives

1. **`Model/Settings.cs`**: a public property with a default and an XML doc. Flow stores it with `LoadSettingJsonStorage<Settings>()` / `SaveSettingJsonStorage<Settings>()` in `%APPDATA%\FlowLauncher\Settings\Plugins\Flow.Launcher.Plugin.OpenTodo\Settings.json`. Keep logic out of the property; put it in a method (example: `GetQuickAddLanguages()`).
2. **`View/SettingsView.xaml`**: add a `RowDefinition` and the row (label `TextBlock` with `Style="{StaticResource Label}"` + control) at the right place, then renumber the following `Grid.Row`s. Bind with `{Binding Settings.Xxx, Mode=TwoWay}`.
3. **`ViewModel/SettingsViewModel.cs`**: only if the panel needs more than the bare value, for example a display list (`TaskViews` with `ViewOption(Value, Name)` for an enum) or a computed hint (`LanguagesHint`).
4. **Readme.md**: the settings table (default and meaning).
5. **Use it** where needed. Services get the same `Settings` instance in their constructor, so changes apply without restarting.

## Saving

- `LostFocus` on the panel → `SettingsViewModel.Persist()` (save only).
- `Unloaded` → `Save()`: save, `Invalidate()` the repository and `Warmup()` again, so a new server or token applies at once.
- "Test connection" saves first and then calls `GET /me`.

## Dark mode and Flow themes (this went wrong once)

- **No `Style` on input controls** (`TextBox`, `ComboBox`, `CheckBox`, `PasswordBox`, `Button`), not even a `BasedOn` one with only margins. An explicit style replaces Flow's implicit theme styles, and the boxes turn white in dark mode. Set `Margin`, `Width` and alignment directly on the control.
- Never set colors (`Foreground`, `Background`). Use `Opacity="0.7"` for hint text (the `Hint` style is only for `TextBlock`).
- Enums in a `ComboBox`: `ItemsSource` = a list of `ViewOption`, `DisplayMemberPath="Name"`, `SelectedValuePath="Value"`, `SelectedValue` bound to the setting. Never show raw enum names.

## Secrets

- The API token: `ApiToken` is `[JsonIgnore]` and only in memory. `ApiTokenEncrypted` is what is stored (DPAPI, CurrentUser, via `Helpers/SecureValueProtector`). A new secret follows the same pair pattern.
- The `PasswordBox` cannot bind. `SettingsView.xaml.cs` fills it on `Loaded` and writes it back on `PasswordChanged`.
- Never log, print or write a secret into a tracked file.

## Panel fails to load

"Could not load file or assembly 'Flow.Launcher.Plugin.OpenTodo, Version=x.y.z.65535'" means the 4-part `AssemblyVersion` in the csproj was broken (see `local-run-and-test`). Other XAML errors appear in Flow's log under the plugin's settings panel.
