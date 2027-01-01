# Battle Map Interface

What the Player sees and does on the battle map. The rules behind it are in [combat.md](combat.md), and the map itself is in [battle-maps.md](battle-maps.md).

> This is a starting point. It holds the interface notes that were in `battlefield-maps.md`, and is to be filled in as the screen is designed.

## Built today

### Opening a battle from the campaign map

A campaign tile with a battle being fought on it shows crossed swords in its top-left corner, and "Battle in progress" in its tooltip. The Player sees them on any tile in sight, whoever is fighting. The client draws them from the tile's [Disputed](../campaign-map/tile-ownership.md) status, so they go when the battle ends.

Double-clicking the tile opens the battle. If the Player has no units in it, an alert says "You're not part of this battle" instead. A battle comes before a settlement on the same tile, so the Settlement Manager cannot be opened by double-clicking until the battle is over.

### Markers

A Force is drawn as one marker, with the icon of its unit with the most healthy troops and a health bar for the whole Force.

### Deployment panel

While the Player has undeployed units, the side panel has a **Deployment** tab, and opens at it as the map opens. Its `ForceDeploymentPanel` is headed by the Player's ruler, title first, and lists the units in one section for each area, headed by the area and how many entries it still has to deploy. Clicking a **Forces to deploy** notification opens the tab at that Force's section. A border surrounds each Command, and each of its groups is one entry inside. A Command starts with a group for each of its Unit Types. An entry shows the Force's name and its healthy and injured troops, as in "Settler (30/5)" or "Spearman Command (30/5)". The server sends the name, by the rule in [Force Selection Toolbar](../units/force-selection-toolbar.md#a-force-of-several-units-is-a-bordered-group). A group of several units shows its largest unit's picture, with their healthy and injured troops each added together. When a Command has more than one group, each shows the name of its Unit Type instead, as in "Spearman (30/5)". Notifications for groups that need orders are named the same way. An enemy's undeployed units are never sent to the Player.

The Player deploys by dragging an entry onto the map. What may be dropped where is in [Deploying](combat.md#deploying).

- Clicking an entry scrolls to where it can be dropped: sideways to the column for west or east, or to the first row of the area for north, south or centre. A faint green rectangle marks the area until the map is clicked or a Force is deployed there.
- While an entry is dragged, the rectangle marks its deployment area, and the tile it would land on is marked more strongly. A drop on a free tile inside it deploys everything in the entry. A drop anywhere else changes nothing.
- The deployed Force is selected, so that what it sees shows at once.
- When the server refuses a drop, the Force stays in the panel and the reason is shown.

### Splitting

The rules are in [Dividing a Command or a unit](combat.md#dividing-a-command-or-a-unit). In both dialogs, parts of different Unit Types cannot be joined or dragged together, and a part that already mixes them has to be separated before the split can be confirmed.

- **Before deployment:** the Split icon, at the top of each Command with something to divide, opens the campaign map's split dialog on the groups as they are now, with each unled unit as a single card.
- **On the map:** the Split action is in the toolbar of the selected Force. The split dialog shows the nine tiles below the parts, headed "Select destination after split", laid out and drawn as they are on the map but without heights. Tiles that cannot be chosen are hatched in red. Each part has a green tick once it has a tile, and says "Please select destination" until then. Force 1, the part the others are cut from, is always on the current tile and cannot be moved. Every other part has to be dragged onto a tile of its own. A tile closed to a part takes no drop and says why.

### Toolbars and movement

On the toolbar and in the **Forces** tab, a border surrounds a Force of several units. The border depends on the whole Force, so a single unit split off a Command of several, or deployed before the rest, keeps it. Each card shows its healthy and injured troops, as in "30/5".

The rest is described with the features it belongs to: the selected Force, its movement and the tile it stands on in [What the client is told](../units/unit-movement.md#what-the-client-is-told--built), and the actions strip in [Force context action toolbar](../units/force-context-action-toolbar.md).

## Ideas

None of these is agreed or built. They follow from the [deployment design](combat.md#deployment-design).

- **Move together:** order several units, such as a whole Command, to move as one while keeping their shape.
- **Deploy as a line:** place a whole Command along its deployment area in one action, rather than dragging each unit.
- **Merging:** step one part of a unit onto another to rejoin them.
- **Tile limit:** show each unit's "max per tile", and say so when a unit must be divided before it can deploy.

## Open questions

- With one Unit Type on each tile, a Command of several types takes an order to move each of them. Is "move together" needed, and should it work for any selection of units or only for a Command?
- How is a split or merge started quickly enough to react to the enemy, without opening a dialog each time?
- How does the map show which units belong to the same Command, and so share sight?
- How does the map show which parts belong to the same unit, and so can merge?
