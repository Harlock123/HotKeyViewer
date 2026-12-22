# HotKeyViewer

A .NET 10 desktop app that shows every hotkey Hyprland currently has bound —
the defaults, anything you added, and anything you remapped — in a floating,
searchable window.

> **Why this isn't an Omarchy plugin.** An Omarchy plugin is QML loaded into
> the live `omarchy-shell` process, and `omarchy plugin add` only clones and
> validates a git repo — it never builds, never runs an install hook, never
> asks for sudo. A 22 MB AOT binary and its Skia/HarfBuzz libraries cannot be
> delivered that way. The alternatives were a thin QML wrapper over a
> separately installed binary, which is a two-step install and so gives up the
> one thing the plugin system is for, or a full QML rewrite that would discard
> the C# codebase and its tests. Installing the binary and binding a key is
> simpler than either, so that is what this does.

![All bindings, grouped, with your own listed first](docs/screenshot.png)

Each row shows the chord as keycaps, what it does, the command it runs, and the
config file and line number it came from. Bindings you defined yourself are
tagged `YOURS`; ones that replace a default are tagged `REMAPPED`.

It also does a little more than look:

- an action bound to more than one chord is badged, so
  [duplicates](#duplicates) are visible rather than something you have to notice
- `Delete` [removes a binding](#removing-a-binding), choosing an approach that
  survives distribution updates and never breaks a loop that defines ten
- clicking a source [opens that file in your editor](#jumping-to-the-definition),
  on the line that defines the binding

Click any heading to collapse that section, or `Ctrl+E` to collapse them all
into an overview:

![Every section collapsed, showing the binding count for each](docs/screenshot-collapsed.png)

The window follows the active Omarchy theme, including light ones — the palette,
the control chrome and the light/dark variant all come from the theme, and it
repaints live when you switch:

![The same window under a light theme](docs/screenshot-light.png)

It ships as a self-contained native binary — no .NET on the target machine, and
173 ms from keypress to window. See [Packaging](#packaging).

## Why it reads the compositor *and* the config files

Neither source alone can answer the question.

`hyprctl binds` is authoritative about which chords are live right now, so it
naturally includes everything you added or remapped. But on a Lua-based config
(Hyprland 0.52+, which Omarchy uses) it reports **every** binding as dispatcher
`__lua` with an opaque handle number — it can tell you `SUPER+I` is bound, but
never that it runs `toolbox-toggle`, or which file put it there.

The config files hold that missing half, but they cannot simply be read as text:
a Lua config builds bindings with loops and conditionals, so a static parse both
invents bindings that a disabled branch never created and misses the ones a loop
generated.

So the app runs your config the way Hyprland does, against a stub compositor API
(`src/HotKeyViewer/Sources/scan-lua-config.lua`). Every `hl.bind` call is
recorded along with the file and line that made it, which is what makes "this
one is yours" answerable. The results are then joined onto the live bind list.

Classic `hyprland.conf` setups are supported too, on a straightforward text
walk that follows `source =` includes and expands `$variables` — a hyprlang
config is fully declarative, so reading it is safe.

## Requirements

To **run** a packaged build, nothing but Hyprland — the binary carries its own
runtime and links only `libc` and `libm`. These are used when present and simply
degrade when absent, and the footer says so:

- `lua` — for Lua-based configs, to recover commands and provenance
- `xkbcli` (from `libxkbcommon`) — to name keycode binds such as `code:10`;
  without it a small built-in table covers the common US-layout keys
- `gsettings` — to read the desktop's text-size preference; without it the app
  renders at a text scale of 1

To **build**: the .NET 10 SDK, plus `clang` for the NativeAOT build.

Tested against Hyprland 0.56.2.

## Install

Each [release](https://github.com/Harlock123/HotKeyViewer/releases) has one download per machine:
`HotKeyViewer-linux-x64.tar.gz` (Intel/AMD) or `HotKeyViewer-linux-arm64.tar.gz` (ARM). The
[`latest`](https://github.com/Harlock123/HotKeyViewer/releases/tag/latest) pre-release is the newest build of
`master`. Each holds a single self-contained `hotkeyviewer` program, no .NET needed:

```bash
tar -xzf HotKeyViewer-linux-x64.tar.gz hotkeyviewer
install -m 755 hotkeyviewer ~/.local/bin/
hotkeyviewer install-desktop     # add it to the app launcher, with its icon
hotkeyviewer --version           # HotKeyViewer 1.1.0
```

`install-desktop` writes `hotkeyviewer.desktop` and the icon under `$XDG_DATA_HOME` (else `~/.local/share`),
pointing at the program where it is now; run it again after moving the program, and `uninstall-desktop` takes both
away. Then [bind it to a key](#bind-it-to-a-key).

HotKeyViewer is Linux-only (it reads Hyprland's bindings), so there are no Windows or macOS builds.

## Build and run

```bash
dotnet run --project src/HotKeyViewer              # open the window
dotnet run --project src/HotKeyViewer -- --toggle  # open it, or close it if open
dotnet run --project src/HotKeyViewer -- --print   # list bindings as text
dotnet run --project src/HotKeyViewer -- --version # print the version
dotnet test                                        # run the test suite
```

## Packaging

A stock .NET publish of an Avalonia app is 36 files. Both packaged builds cut
that down and need no .NET installed on the target:

```bash
./packaging/build.sh                  # NativeAOT (default)
./packaging/build.sh --single-file    # one self-extracting file
./packaging/build.sh --rid linux-arm64
```

Output lands in `dist/<mode>/<rid>/` with a `.tar.gz` beside it.

| | NativeAOT | Single file |
| --- | --- | --- |
| Files | 3 | **1** |
| On disk | **35 MB** | 48 MB |
| Archive | **15 MB** | 41 MB |
| Launch to window | **173 ms** | 2223 ms |

**NativeAOT is the default, and the one to use for a keybinding.** It is a real
native executable, compiled ahead of time, so there is no runtime to start and
nothing to unpack — 173 ms to a window against 2.2 s, which is the difference
between a keypress feeling instant and feeling broken. The cost is that it is
not literally one file: `libSkiaSharp.so` and `libHarfBuzzSharp.so` are native
libraries that cannot be linked into an AOT image, so they sit beside the binary.
The launcher resolves them through `/proc/self/exe`, so a symlink from
`~/.local/bin` works fine.

**Single file** is there for when the artifact must be exactly one file. The
runtime unpacks itself to a temp directory on every launch, which is where the
two seconds go — fine for a manually launched tool, poor for a hotkey.

The AOT build also emits `hotkeyviewer.dbg`. It is larger than the binary and is
kept out of the archive, but keep it next to the build: it is what symbolicates
a stack trace if the app ever dumps core.

To install to `~/.local` and register a desktop entry:

```bash
./packaging/install.sh          # builds AOT, installs, symlinks onto PATH
MODE=single-file ./packaging/install.sh
```

`install.sh` ends by running the installed program's `install-desktop`, so the launcher entry carries the icon.
The releases are the single-file build, made by CI (`.github/workflows/build.yml`), which checks with
`tools/check_single_file.py` that Skia's and HarfBuzz's native libraries are packed inside.

### The icon

`src/HotKeyViewer/Assets/AppIcon.svg` draws it: a list of key chords, each two keycaps beside a bar for what it
does. `AppIcon-small.svg` is the same on a pixel grid for 16 to 24 px. `Assets/make-icons.sh` (rsvg-convert and
ImageMagick) renders `AppIcon.ico` (the window's icon), `AppIcon.png` (what `install-desktop` writes) and
`AppIcon.icns`.

## Using it

| Key | Action |
| --- | --- |
| `SUPER+SHIFT+K` | open the window, or close it if it is already open |
| any character | jump to the search box and start filtering |
| `Delete` | remove the selected binding, after confirmation |
| click a source | open that config file in your editor, on the defining line |
| click a heading | collapse or expand that section |
| `Ctrl+E` | collapse every section, or reopen them all |
| `Esc` | clear the search, or close the window if the search is empty |
| `Ctrl+R` | re-read the compositor and the config files |

Typing filters; `Down` moves out of the search box and into the results, after
which the arrow keys walk headings and bindings alike. `Enter` toggles a heading
or opens a binding's source.

Search matches the chord, the action, the command, and the source file name, and
every term has to match — `super work` narrows to workspace bindings on SUPER.
The `All` / `Yours` / `Defaults` chips filter by who defined the binding.

Sections start expanded and remember what you collapse, including across
filtering and searching. While a search is running every section is forced open,
so a match can never hide inside a collapsed one and read as "no results".

### Duplicates

An action reachable by more than one chord is badged `N KEYS`, and the
**Duplicates** chip narrows the list to just those — useful for spotting that,
say, `Browser` sits on both `SUPER+SHIFT+B` and `SUPER+SHIFT+RETURN`.

![Two Browser bindings badged 2 KEYS, with the private-window one unbadged](docs/screenshot-duplicates.png)

Note the third row: `Browser (private)` runs the same binary with a different
flag, so it is a separate action and is deliberately not badged.

Bindings are matched on their **command**, not their description, so
`omarchy-launch-browser --private` is correctly a different action rather than a
third copy of the browser. Lua closures are excluded: they all render as
`<lua function>` because there is no recoverable text, and grouping on that would
call every unrelated closure a duplicate of the others.

Being badged is not a defect — some duplicates are deliberate, like play and
pause both reaching `playPause`. It is a prompt to look, not a cleanup list.

### Removing a binding

Select a binding and press `Delete`. Nothing is written until you have seen the
exact edit and confirmed it, a timestamped backup is taken first, and the change
is rolled back automatically if Hyprland rejects the resulting config.

![The removal prompt, showing the exact override that will be appended](docs/screenshot-remove.png)

Deleting the definition is almost never the right move, so the tool picks an
approach per binding:

| Defined in | That line defines | What happens |
| --- | --- | --- |
| your own config | exactly 1 binding | the definition is commented out |
| your own config | more than 1 (a loop) | an `unbind` override is appended |
| your distribution | anything | an `unbind` override is appended |

The two override cases exist because editing the definition would be wrong.
Most bindings live under `/usr/share/omarchy/`, where an edit is reverted by the
next update. And many come from loops: one line of Omarchy's `tiling.lua` makes
ten workspace bindings, so removing that line would take out all ten. An
override works per chord and is immune to both — which is also why the app
records the number of bindings each config line produces.

The override names the **raw** chord, not the one on screen: a keycode binding
shown as `SUPER + 1` is written as `hl.unbind("SUPER + code:10")`, because the
displayed symbol would not match.

### Jumping to the definition

Clicking a row's source label (`bindings.lua:90`) opens that file in your editor
at that line. The editor comes from Omarchy's recorded default
(`~/.local/state/omarchy/defaults/editor`), then `$VISUAL`, then `$EDITOR`,
then `nvim`. Note that `$EDITOR` is itself `omarchy-launch-editor` on Omarchy, so
it is deliberately skipped rather than being asked to edit files with itself.

Since no two editors agree on how to open at a line, the argument is built per
editor — `-g file:line` for VS Code, `+line file` for vim and nano, `file:line`
for Zed and Helix, `--line N file` for JetBrains — falling back to just the file
for an editor that is not recognised. The launch is delegated to
`omarchy-launch-editor` when present, since it already knows whether the chosen
editor needs a terminal around it.

Source labels under `/usr/share/omarchy/` say so on hover: they open fine, but
edits there are overwritten by the next `omarchy update`.

### Bind it to a key

Lua config (`~/.config/hypr/bindings.lua`):

```lua
o.bind("SUPER + SHIFT + K", "Hotkey viewer", { launch = "hotkeyviewer --toggle" })
```

`--toggle` makes one key both open and dismiss the window: the app looks for
another copy of itself and terminates it rather than opening a second. The check
is by process, not by window — this app owns exactly one window and exits with
it, and asking the compositor would mean matching on the title, since the
Wayland backend leaves the app_id empty.

Classic config (`~/.config/hypr/hyprland.conf`):

```conf
bindd = SUPER SHIFT, K, Hotkey viewer, exec, hotkeyviewer --toggle
```

### Floating window

The app asks Hyprland to float and centre it at startup, so no configuration is
needed. The rule is registered over IPC and lasts only for the current session —
it never writes to your config. Note that on a Lua config `hyprctl keyword` is
rejected outright ("keyword can't work with non-legacy parsers"), so the rule
goes through `hyprctl eval` instead; the app tries both.

To make it permanent, add the equivalent to your own config:

```lua
-- Matches on title, because the Wayland backend leaves the app_id empty.
o.window({ title = "^Hyprland Hotkeys$" }, { float = true, center = true })
```

## On a non-Omarchy Hyprland

Everything Omarchy-specific is optional, and the app adapts rather than
degrading. On a stock Hyprland install (Arch, Fedora, Ubuntu, whatever):

- **Config** is read by the hyprlang walker, which follows `source =` includes,
  expands `$variables`, and handles `bind`/`bindd`/`bindm` and `unbind`.
- **Commands** come straight from `hyprctl binds`, which on a stock install
  reports real dispatcher names (`exec`, `movefocus`) instead of the opaque
  `__lua` a Lua config produces. So the whole thing works with **no `lua`
  installed at all** — that dependency exists only for Lua configs.
- **The float rule** falls back to `hyprctl keyword windowrule`, which is what a
  hyprlang config accepts; `hyprctl eval` is the Lua-config path.
- **Theming** falls back to the built-in dark palette when there is no Omarchy
  theme to read.
- **Text scale** falls back to 1.0 when `gsettings` is absent, and
  `HOTKEYVIEWER_TEXT_SCALE` overrides it.

Two things change shape, because a stock install has no distribution layer —
every binding is yours:

- The **Yours / Defaults** chips are hidden, since they would offer a choice
  between everything and nothing, and the status line drops its "N yours" count.
- **Grouping** falls back to what each binding does (Windows & Workspaces, Media
  & Hardware, System, Applications) instead of which file defined it, because
  filing every binding under "Your bindings" would collapse the list into a
  single group.

Optional tools, if you want the full experience:

| Distro | Package |
| --- | --- |
| Arch | `libxkbcommon` (xkbcli), `glib2` (gsettings) |
| Fedora | `libxkbcommon-tools`, `glib2` |
| Debian/Ubuntu | `libxkbcommon-tools`, `libglib2.0-bin` |

`tests/HotKeyViewer.Tests/VanillaHyprlandTests.cs` pins this behaviour by
simulating a stock install — hyprlang config, real dispatchers, no defaults
layer. It has not yet been run against a real non-Omarchy machine, so treat the
VM as the confirmation step rather than a formality.

## HiDPI and text scaling

Two separate settings decide how large this app should be, and it honours both.

**Display scale** comes from the compositor. The app runs on Avalonia's native
Wayland backend (`UseWaylandWithFallback`, with `UsePlatformDetect` supplying the
X11 fallback that must be configured first). That matters on a fractionally
scaled output: going through XWayland on a `scale = 1.6` monitor with Hyprland's
`xwayland:force_zero_scaling` means the toolkit is handed a surface it believes
is 1:1, so it lays the whole UI out at scale 1 and everything renders at roughly
⅔ of its intended size. A native Wayland surface is told the real fractional
scale, so it renders at 1.6 and stays crisp.

**Text size** is a separate user preference that the display scale says nothing
about. On a GNOME-settings desktop it is `org.gnome.desktop.interface
text-scaling-factor`, which is what Omarchy's `omarchy-display-text-size` writes
(it anchors 12px to a factor of 1.0, so a text size of 20px becomes 1.6364).
Every GTK app multiplies its fonts by it *on top of* the display scale, and
nothing in Avalonia reads it. `DisplayMetrics` reads it once at startup and
`ScaledResources` publishes the scaled font sizes the XAML binds to; the window
grows by the same factor so larger type still has room, clamped to 90% of the
screen.

Override the text scale with `HOTKEYVIEWER_TEXT_SCALE=1.0` if your desktop keeps
the setting somewhere else, or to check what it looks like unscaled.

## Theming

The window follows the active Omarchy theme and repaints when it changes — no
restart. `omarchy-theme-set` replaces the whole `~/.local/state/omarchy/current/theme`
directory and then writes `theme.name`, so the app watches that *file* in the
parent directory rather than anything inside the theme directory, which is
deleted and recreated on every switch and would silently invalidate a watch.

Only three colours are taken straight from the theme's `colors.toml` —
`background`, `foreground` and `accent` (falling back to the blue ANSI slot when
a theme sets no accent). Every other tone is mixed between the background and
the foreground, so a theme that defines only the basics still gets legible
borders, muted text and hover states, and the mixing runs in the right direction
on light themes as well as dark ones. Light themes also flip Avalonia's theme
variant, so Fluent's own scrollbars and text box do not stay dark on a pale
window. Badges reuse the palette's own green and yellow rather than fixed
colours.

With no Omarchy install the app uses its built-in dark palette.

### A caveat on window matching

Avalonia.Wayland 12.1.1 never calls `xdg_toplevel.set_app_id`, so Hyprland
reports an **empty class** for the window and no `class:` rule can match it. The
app therefore registers its float rule against both the class (which the X11
fallback does set) and the window title. The same limitation means the desktop
entry's `StartupWMClass` only takes effect under X11.

## Layout

```
src/HotKeyViewer/
  Sources/          reading the compositor and the config files
    HyprctlBindsReader.cs    parses `hyprctl binds`
    LuaConfigScanner.cs      runs a Lua config against a stub API
    scan-lua-config.lua      the stub API itself
    ConfConfigScanner.cs     walks classic .conf files
    KeycodeResolver.cs       code:10 -> the key it prints
  Services/
    HotKeyCatalog.cs         joins the live binds to their definitions
    DisplayMetrics.cs        text-scale and screen size
    ScaledResources.cs       publishes the scaled font sizes to XAML
    OmarchyTheme.cs          reads colors.toml and watches for theme switches
    ThemeResources.cs        maps the palette onto the UI's brushes
    SingleInstance.cs        the --toggle check
    EditorLauncher.cs        opens a config file at a line
    BindingRemover.cs        plans and applies a removal, with rollback
    DesktopEntry.cs          install-desktop / uninstall-desktop
  Assets/                    the app icon: SVG sources, make-icons.sh and what it renders
  ViewModels/ Views/         the window
tests/HotKeyViewer.Tests/    parser, merge and filter tests
packaging/
  build.sh                   monolithic builds (AOT / single file)
  install.sh                 build + install into ~/.local, then install-desktop
  release-install.md         the start of every tagged release's notes
tools/check_single_file.py   CI check that the single file packs its native libraries
```

## Notes

- `hyprctl binds -j` is deliberately **not** used: its JSON drops the key for
  keycode binds (reporting an empty `key` and a zero `keycode`, losing
  `SUPER + code:10` entirely) and has a history of emitting malformed JSON when
  a bind argument contains quotes. The plain-text form carries the full key.
- `--print` writes the same data as text, so it works over SSH.
- `--version` (`-v`) prints `HotKeyViewer <version>` and exits without opening a window.
- `--debug-keycodes` shows how a few raw key tokens resolve on this keyboard,
  which is the first thing to check if a chord displays oddly.
