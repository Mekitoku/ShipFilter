# Ship Filter

Client plugin for Space Engineers 1, loaded by [Pulsar](https://github.com/SpaceGT/Pulsar).

It adds a rocket button next to the eye button on the **Control Panel** tab of the terminal. The button limits the block list to the current ship, like the ship filter on the **Inventory** tab.

- **Dark button:** blocks of all connected ships are shown (game default)
- **Highlighted button:** only the current ship is shown, including subgrids on rotors, hinges and pistons

## Good to know

- Ships docked by a connector are hidden.
- Hidden blocks are removed from the selection, so they are not changed by accident. Only the blocks of a selected group stay selected.
- A block group stays visible if at least one of its blocks belongs to the current ship. It still controls all of its blocks.
- The setting is kept until the game is closed.
- Client side only. Nothing is changed on the blocks or the server, and other players do not need the plugin.
- The tooltip is available in English and German.

[Better Terminal](https://github.com/viktor-ferenczi/se-better-terminal) has a similar mode in its block filter dropdown list, next to many other features. This plugin is for those who only want a single button.

## How it works

The plugin has no Harmony patches and no dependencies. It reads the private fields of the terminal screen by reflection and sets the visibility of the list items while the terminal is open. If the game changes in a way the plugin does not expect, it turns itself off and writes the reason to the game log, marked with `[ShipFilter]`.

## Build

```
dotnet build ClientPlugin -c Release
```

The game folder is detected from Steam. To override it, add `-p:Bin64="<path>\Bin64"`.

## License

[MIT](LICENSE)
