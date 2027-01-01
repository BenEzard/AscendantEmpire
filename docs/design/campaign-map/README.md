# Campaign Map

The campaign map is the strategic world map, made up of **tiles**. (The tactical maps generated for
combat are covered separately in [battle-map/battle-maps.md](../battle-map/battle-maps.md).)

## Properties of the campaign map

- The map has a designated **width** and **height**.
- It may optionally have **vertical and/or horizontal wrapping**, allowing units to circumnavigate
  the map on that axis.
- It may contain **void tiles**, which cannot be entered, seen past, or used to collect assets.

## Documents

| Document | Covers |
| --- | --- |
| [tiles.md](tiles.md) | Tile geography and biome, the assets a biome yields, Player sustenance modifiers, and the total-asset formula. |
| [tile-ownership.md](tile-ownership.md) | Who holds a tile: claims, ownership, occupation, disputes, rebellion and abandonment, the claim supply range, enclosure, and how it is all stored. |
| [tile-yield.md](tile-yield.md) | What a tile yields a Player and who takes it: the yield formula for all seven resources, modifiers and rivers, managed and wild land, the Settlement harvest, how Forces feed, depletion and regrowth on wild land, and the tile toolbar. |
| [support-indicator.md](support-indicator.md) | The tile support indicator: how many turns a tile can feed a set of Forces, and how it is shown. |
| [map-resources.md](map-resources.md) | MapResources on a tile: renewable and stratified MapResources, growth and spread, and how they are discovered. |
| [animals.md](animals.md) | How animals are modelled as MapResources: wild sources and breeds, hunted, captured and exotic animals, shared meats and the hunting technologies that unlock them, and their yields. |
| [vision.md](vision.md) | Vision on the campaign map: Sight, Detection, dense terrain, spotting enemy Forces, and hidden Forces. |
| [infrastructure.md](infrastructure.md) | Infrastructure (terrain improvements) built around settlements. |
