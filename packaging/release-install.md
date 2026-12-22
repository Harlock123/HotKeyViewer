<!-- The start of every tagged release's notes (build.yml prepends it to GitHub's generated changelog). -->
## Install

HotKeyViewer reads Hyprland's key bindings, so it is for Linux only. One download per machine, a single
self-contained program (no .NET to install): `linux-x64` for Intel/AMD, `linux-arm64` for ARM.

Untar it, put `hotkeyviewer` somewhere on your `PATH` (e.g. `~/.local/bin`) and run it. To add it to the app
launcher with its icon, run `hotkeyviewer install-desktop` once (`uninstall-desktop` takes it out again). Bind it to
a key with `hotkeyviewer --toggle`; the README shows how.
