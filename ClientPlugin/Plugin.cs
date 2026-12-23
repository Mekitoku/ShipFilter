using System;
using System.Collections.Generic;
using System.Reflection;
using Sandbox;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Cube;
using Sandbox.Game.GameSystems;
using Sandbox.Game.Gui;
using Sandbox.Game.Screens.Helpers;
using Sandbox.Graphics.GUI;
using VRage;
using VRage.Game;
using VRage.Plugins;
using VRage.Utils;
using VRageMath;

namespace ShipFilter
{
    /// <summary>
    /// Adds a button to the Control Panel tab of the terminal, which limits the block list
    /// to the current ship. It only changes what is displayed locally, never the blocks.
    /// </summary>
    public class Plugin : IPlugin
    {
        private const string ButtonName = "ShipFilterButton";

        // The show all (eye) button is 45 px. The rocket texture has a 10% empty margin on each side.
        private const float IconSizePx = 45f / 0.8f;

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static |
                                         BindingFlags.Public | BindingFlags.NonPublic;

        private FieldInfo _screenField;
        private FieldInfo _panelField;
        private FieldInfo _parentField;
        private FieldInfo _listField;
        private FieldInfo _searchField;
        private FieldInfo _groupBlocksField;
        private MethodInfo _applySearch;
        private MethodInfo _selectionChanged;

        private MyGuiControlButton.StyleDefinition _styleOff;
        private MyGuiControlButton.StyleDefinition _styleOn;

        // Remembered until the game is closed.
        private bool _onlyCurrentShip;
        private bool _disabled;

        private readonly HashSet<MyCubeGrid> _shipGrids = new HashSet<MyCubeGrid>();
        private readonly List<MyGuiControlListbox.Item> _toHide = new List<MyGuiControlListbox.Item>();
        private readonly HashSet<MyTerminalBlock> _selectedGroupBlocks = new HashSet<MyTerminalBlock>();

        public void Init(object gameInstance)
        {
            try
            {
                Type screen = typeof(MyGuiScreenTerminal);
                Type panel = screen.Assembly.GetType("Sandbox.Game.Gui.MyTerminalControlPanel", true);

                _screenField = Field(screen, "m_instance");
                _panelField = Field(screen, "m_controllerControlPanel");
                _parentField = Field(panel, "m_controlsParent");
                _listField = Field(panel, "m_blockListbox");
                _searchField = Field(panel, "m_searchBox");
                _groupBlocksField = Field(typeof(MyBlockGroup), "Blocks");
                _applySearch = panel.GetMethod("blockSearch_TextChanged", Any, null,
                                   new[] { typeof(string), typeof(bool) }, null)
                               ?? throw new MissingMethodException(panel.Name, "blockSearch_TextChanged");
                _selectionChanged = panel.GetMethod("blockListbox_ItemSelected", Any, null,
                                        new[] { typeof(MyGuiControlListbox) }, null)
                                    ?? throw new MissingMethodException(panel.Name, "blockListbox_ItemSelected");

                Log("Loaded");
            }
            catch (Exception e)
            {
                Disable(e);
            }
        }

        public void Update()
        {
            if (_disabled || !MyGuiScreenTerminal.IsOpen)
                return;

            try
            {
                object screen = _screenField.GetValue(null);
                object panel = screen == null ? null : _panelField.GetValue(screen);
                if (panel == null)
                    return;

                var parent = _parentField.GetValue(panel) as IMyGuiControlsParent;
                var list = _listField.GetValue(panel) as MyGuiControlListbox;
                if (parent == null || list == null)
                    return;

                // The game recreates the page, for example on switching to another ship.
                if (parent.Controls.GetControlByName(ButtonName) == null)
                    AddButton(parent);

                if (_onlyCurrentShip)
                    HideOtherShips(panel, list);
            }
            catch (Exception e)
            {
                Disable(e);
            }
        }

        public void Dispose()
        {
        }

        /// <summary>Puts the button left of the show all (eye) button and narrows the search box to make room.</summary>
        private void AddButton(IMyGuiControlsParent parent)
        {
            MyGuiControlBase eye = parent.Controls.GetControlByName("ShowAll");
            MyGuiControlBase search = parent.Controls.GetControlByName("FunctionalBlockSearch");
            if (eye == null || search == null)
                throw new InvalidOperationException("Block search box or show all button not found");

            // Not in Init, because the GUI constants need the renderer, which is not running yet at that point.
            if (_styleOff == null)
            {
                _styleOff = CreateStyle("button_filter_ship", "button_filter_ship_highlight");
                _styleOn = CreateStyle("button_filter_ship_active", "button_filter_ship_active");
            }

            Vector2 eyeTopLeft = MyUtils.GetCoordTopLeftFromAligned(eye.Position, eye.Size, eye.OriginAlign);
            Vector2 searchTopLeft = MyUtils.GetCoordTopLeftFromAligned(search.Position, search.Size, search.OriginAlign);
            float gap = eyeTopLeft.X - (searchTopLeft.X + search.Size.X);
            float step = eye.Size.X + gap;

            search.Size = new Vector2(search.Size.X - step, search.Size.Y);
            search.Position = MyUtils.GetCoordAlignedFromTopLeft(searchTopLeft, search.Size, search.OriginAlign);

            var button = new MyGuiControlButton(
                position: eyeTopLeft + eye.Size / 2f - new Vector2(step, 0f),
                visualStyle: MyGuiControlButtonStyleEnum.SquareSmall,
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_CENTER,
                onButtonClick: OnClick)
            {
                Name = ButtonName
            };
            UpdateButton(button);
            parent.Controls.Add(button);
        }

        private void OnClick(MyGuiControlButton button)
        {
            _onlyCurrentShip = !_onlyCurrentShip;
            UpdateButton(button);

            try
            {
                object screen = _screenField.GetValue(null);
                object panel = screen == null ? null : _panelField.GetValue(screen);
                if (panel == null)
                    return;

                // Let the game recalculate the visibility first (search text and show all).
                var search = _searchField.GetValue(panel) as MyGuiControlSearchBox;
                _applySearch.Invoke(panel, new object[] { search?.SearchText ?? "", true });

                if (_onlyCurrentShip && _listField.GetValue(panel) is MyGuiControlListbox list)
                    HideOtherShips(panel, list);
            }
            catch (Exception e)
            {
                Disable(e);
            }
        }

        private string GetToolTip()
        {
            if (MySandboxGame.Config?.Language == MyLanguagesEnum.German)
            {
                return _onlyCurrentShip
                    ? "Nur dieses Schiff: Blöcke angedockter Schiffe sind ausgeblendet.\nKlicken, um alle Schiffe zu zeigen."
                    : "Alle Schiffe: Auch Blöcke angedockter Schiffe werden angezeigt.\nKlicken, um nur das aktuelle Schiff zu zeigen.";
            }

            return _onlyCurrentShip
                ? "This ship only: blocks of docked ships are hidden.\nClick to show all ships."
                : "All ships: blocks of docked ships are shown, too.\nClick to show the current ship only.";
        }

        private void UpdateButton(MyGuiControlButton button)
        {
            button.CustomStyle = _onlyCurrentShip ? _styleOn : _styleOff;
            button.SetToolTip(GetToolTip());
        }

        /// <summary>
        /// Rocket icon of the ship filter on the Inventory tab. Focus has no color of its own,
        /// because it would hide the on/off state right after a click.
        /// </summary>
        private static MyGuiControlButton.StyleDefinition CreateStyle(string normal, string hover)
        {
            MyGuiCompositeTexture hoverTexture = CreateTexture(hover);
            return new MyGuiControlButton.StyleDefinition
            {
                NormalFont = "Blue",
                HighlightFont = "White",
                NormalTexture = CreateTexture(normal),
                HighlightTexture = hoverTexture,
                FocusTexture = hoverTexture,
                ActiveTexture = hoverTexture,
                BackgroundColor = Vector4.One
            };
        }

        private static MyGuiCompositeTexture CreateTexture(string name)
        {
            return new MyGuiCompositeTexture
            {
                LeftTop = new MyGuiSizedTexture
                {
                    SizePx = new Vector2(IconSizePx),
                    Texture = @"Textures\GUI\Controls\" + name + ".dds"
                }
            };
        }

        private void HideOtherShips(object panel, MyGuiControlListbox list)
        {
            if (!CollectShipGrids())
                return;

            _toHide.Clear();
            foreach (MyGuiControlListbox.Item item in list.Items)
            {
                if (item.Visible && !BelongsToShip(item.UserData))
                    _toHide.Add(item);
            }

            if (_toHide.Count > 0)
            {
                // Bulk mode, otherwise the list refreshes its scrollbar for each item.
                bool wasBulk = list.IsInBulkInsert;
                list.IsInBulkInsert = true;
                try
                {
                    foreach (MyGuiControlListbox.Item item in _toHide)
                        item.Visible = false;
                }
                finally
                {
                    list.IsInBulkInsert = wasBulk;
                    _toHide.Clear();
                }
            }

            // Also needed if nothing was hidden just now: the game can select blocks which are already hidden.
            if (DeselectOtherShips(list.SelectedItems))
                _selectionChanged.Invoke(panel, new object[] { list });
        }

        /// <summary>
        /// Hidden blocks must not stay selected, they would be changed without the player noticing.
        /// Blocks of a selected group are kept, because the group controls all of its blocks.
        /// </summary>
        private bool DeselectOtherShips(List<MyGuiControlListbox.Item> selected)
        {
            // Groups first, a group without any block on this ship must not keep its blocks selected.
            int removed = selected.RemoveAll(item => item.UserData is MyBlockGroup && !BelongsToShip(item.UserData));

            _selectedGroupBlocks.Clear();
            foreach (MyGuiControlListbox.Item item in selected)
            {
                if (item.UserData is MyBlockGroup group &&
                    _groupBlocksField.GetValue(group) is IEnumerable<MyTerminalBlock> blocks)
                    _selectedGroupBlocks.UnionWith(blocks);
            }

            removed += selected.RemoveAll(item => item.UserData is MyTerminalBlock block &&
                                                  !BelongsToShip(block) && !_selectedGroupBlocks.Contains(block));
            _selectedGroupBlocks.Clear();
            return removed > 0;
        }

        /// <summary>
        /// Same as the ship filter of the inventory: the grid and its subgrids on rotors, hinges
        /// and pistons, but nothing which is only docked by a connector.
        /// </summary>
        private bool CollectShipGrids()
        {
            _shipGrids.Clear();

            var entity = MyGuiScreenTerminal.InteractedEntity;
            MyCubeGrid grid = entity as MyCubeGrid ?? (entity as MyCubeBlock)?.CubeGrid;
            if (grid == null)
                return false;

            _shipGrids.Add(grid);
            var group = MyCubeGridGroups.Static?.Mechanical.GetGroup(grid);
            if (group != null)
            {
                foreach (var node in group.Nodes)
                    _shipGrids.Add(node.NodeData);
            }
            return true;
        }

        private bool BelongsToShip(object userData)
        {
            if (userData is MyTerminalBlock block)
                return _shipGrids.Contains(block.CubeGrid);

            // Groups stay visible if at least one of their blocks belongs to the ship.
            if (userData is MyBlockGroup group &&
                _groupBlocksField.GetValue(group) is IEnumerable<MyTerminalBlock> blocks)
            {
                foreach (MyTerminalBlock member in blocks)
                {
                    if (_shipGrids.Contains(member.CubeGrid))
                        return true;
                }
                return false;
            }

            return true;
        }

        private static FieldInfo Field(Type type, string name)
        {
            return type.GetField(name, Any) ?? throw new MissingFieldException(type.Name, name);
        }

        /// <summary>Turns the plugin off instead of crashing the game, for example after a game update.</summary>
        private void Disable(Exception e)
        {
            _disabled = true;
            Log("Disabled because of an error: " + e);
        }

        private static void Log(string text)
        {
            MyLog.Default?.WriteLineAndConsole("[ShipFilter] " + text);
        }
    }
}
