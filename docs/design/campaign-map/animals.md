# Animals

Part of the [Campaign Map](README.md) design.

How animals are modelled as [MapResources](map-resources.md): which animal goes on the map, what hunting it yields, how a Player comes to keep it, and how hunting it and its meat are unlocked. The RS-85 Epic in the Planner holds the short directives; this file holds the reasoning behind them.

## Accuracy first

An animal lives where the real animal lives, expressed as the game's Biomes and Geographies. Herd sizes, growth and recovery follow the real animal too: elephants come in small, slow-breeding herds, small game multiplies fast.

Mountain animals (ibex, wild goats) live on **Hilly** ground, never Mountainous. A Mountainous tile cannot be entered (`CampaignGeography.IsTraversable`), so a herd placed there could never be hunted.

## Every animal earns its place

An animal goes on the map only if it brings something no other animal does: a new Asset, a domestication already in the technology tree, life in a biome that has none, or a distinct animal for the menagerie. Otherwise an existing animal stands for it, as Game Birds stand for partridge, grouse, pheasant and wildfowl, and Small Game stands for rabbit, hare, beaver and fox.

## The wild animal, not the breed

A MapResource is the **wild animal**. A domestic animal comes from its real wild ancestor, which is what a Player finds and later captures:

| Domestic animal | Wild source on the map |
| --- | --- |
| Cattle | Aurochs |
| Pig | Wild boar |
| Goat | Bezoar (not the ibex) |
| Sheep | Wild sheep (mouflon, urial, argali) |
| Horse | Wild horse |
| Donkey | African wild ass |
| Camel | Wild camel |
| Water buffalo, reindeer | Their wild forms |
| Chicken | Red junglefowl |
| Dog | Wolf |

A **breed** is the product of selective breeding, not a different wild animal, so it is never a MapResource. The Mongol-type steppe pony is a unit body variant of the horse. Once penned Livestock can breed, breeds may also become grades of the live Asset, so a Player can improve their stock.

## Three paths

Every animal follows one of three paths.

| Path | What happens | Examples |
| --- | --- | --- |
| **Hunted, then captured** | Hunted once its hunting technology is discovered. A domestication technology later moves the MapResourceType to Capture, so it yields the live animal, and grants that live Asset under the **Livestock** metacategory, in the **Pens** storage class. | Camel, horse, donkey, sheep, wild boar, aurochs, water buffalo, reindeer, wolf, junglefowl |
| **Hunt-only** | Never domesticated, so there is no live Asset and nothing to capture. | Ibex, deer, bison, bears, rhinos, seals, whales, turtles, small game |
| **Exotic** | Hunted like any other animal, then captured for a menagerie once one can be built, and kept for prestige, diplomatic gifts or arena games rather than food. | Lion, tiger, giraffe, zebra, crocodile, primates |

A unit of a herd's quantity is **one animal**, not one meal, so that a capture can take whole animals.

Some animals were **tamed, not domesticated**: caught wild and trained, rarely bred in captivity. Elephants are the example, unlocked by Elephant Taming rather than a domestication technology. They take the capture path, but a captured elephant does not breed in pens.

Only the habitat of the wild source yields the live animal, so domestication depends on reaching or holding that country: camels need the desert, chickens the jungle.

## Meat

Meats are kept **separate for food variety**: a diet drawn from several meats will earn bonuses. But **close kin share one meat**, because their meat is no different on the plate:

| Meat | Animals |
| --- | --- |
| Equine Meat | Horse, donkey, zebra |
| Goat Meat | Ibex, wild goat |
| Mutton | Wild sheep |
| Pork | Wild boar |
| Beef | Aurochs, bison, water buffalo |
| Venison | Deer, reindeer |
| Camel Meat | Camel |
| Poultry | Every bird: game birds, junglefowl |
| Small Game Meat | Small game, turtle, crocodile, primates |
| Canine Meat | Wolf, dog |
| Big Game Meat | Elephant, rhino, bear, giraffe, lion, tiger |

Big Game Meat stands for megafauna and the big cats as a whole: meat from either is rarely eaten and not a distinct dish worth its own variety bonus. Every meat is a member of the human-food supply set.

### Unlocking an animal and its meat

Every animal requires research to extract. A hunting technology grants both the animal and its meat, chosen by the **size of the animal**:

| Technology | Meats | Animals on the map |
| --- | --- | --- |
| Small Game Hunting | Poultry, Small Game Meat | Game birds, junglefowl |
| Medium Game Hunting | Mutton, Goat Meat, Pork, Venison, Canine Meat | Wild sheep, ibex, wild boar, wolf, wild reindeer |
| Large Game Hunting | Equine Meat, Camel Meat, Beef, Big Game Meat | Bison, camel, horse, donkey, elephant, wild water buffalo |

Until then the Player sees a herd but cannot harvest it, take it or feed from it (see "Research first" in [map-resources.md](map-resources.md#mapresourcetypes)). A tile's own Hunt needs no technology.

A meat shared by animals of different sizes sits in the tier of its **largest** animal: Equine Meat is Large Game Hunting because of the horse, though the donkey alone would be Medium. The donkey is granted there too, since unlocking it sooner would yield a meat the Player cannot see.

Every meat must be granted by something. A meat nothing grants is one the Player never unlocks, so a hunted herd would yield an Asset they cannot see.

Small Game Hunting also grants **Eggs** and **Feathers**, and raises the tile's own Hunt by 50% in every biome. Eggs are not a meat of their own animal but sit beside Poultry in the Meat category and the human-food supply set. No MapResource yields them: they are produce (see [Not part of seeding](#not-part-of-seeding)).

## Yields

| Yield | Default | Notes |
| --- | --- | --- |
| Meat | On | One of the shared meats above. |
| Bone | On | |
| Hides | Off | Switched on by Hide Scrapers once technologies can write yield switches (see [Switches](map-resources.md#switches)). |
| Feathers | Off | As Hides, for birds, though no technology is chosen yet to switch them on. |
| Furs | Off | As Hides, switched on by the Furs technology, which also grants the Asset. |
| Antler | On | From deer and reindeer. Medium Game Hunting grants the Asset. |
| By-products | Varies | Ivory, Horn, Fat, Blubber, Oil, Shell, Honey, Wax, Silk. Each is added by the first animal that needs it. |

An animal kept for something other than food still yields meat when hunted, if people ate it: wolves and dogs were eaten. Only an animal with no real food value (honeybees, silk moths) yields no meat.

## Not part of seeding

Seeding an animal puts it on the map and has its hunting technology grant it. These are separate pieces of work:

| Piece | Planner |
| --- | --- |
| A technology moving a MapResourceType to Capture, and capture itself | RS-89 |
| Technologies writing yield switches, so Hide Scrapers turns Hides on | RS-91 |
| Penned Livestock producing Assets each round (eggs, milk, wool), breeding, upkeep and slaughter | RS-97 |
| The menagerie for exotic animals | RS-124 |
| A ridden or worked animal's unit body and template | UD-72 tasks |

## Process

- One Planner task per animal or animal group in RS-85, and one commit per task.
- A ridden or worked animal also gets a UD-72 task for its unit body and template, linked to its RS task as a Relationship.
- An animal whose domestication or taming technology is missing gets a Technology task, which is a prerequisite of its UD task.
- Seed-data tests check the logic (habitats resolve, yields name seeded Assets, codes are unique), never a specific animal.
