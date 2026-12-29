# Food simulator

The food simulator plays out one Settler and the village it founds, Round by Round, without playing the game. It answers balancing questions such as "how much Forage must a Settler start with to survive founding on a desert?" by running the game's own calculators over a scenario. It has no API or page: it is called in code, through `FoodSimulation.Run(scenario, values)`.

## The parts

| Part | What it does |
| --- | --- |
| [FoodSimulationScenario](../../AscendantEmpire.Application/Features/FoodSimulator/Classes/FoodSimulationScenario.cs) | What to play: the Settler, the land, when it founds, the rations and how many Rounds. |
| [FoodSimulationValues](../../AscendantEmpire.Application/Features/FoodSimulator/Classes/FoodSimulationValues.cs) | The catalogue figures to play it with: Biomes, MapResource types, diets, the Settler design and the village's build points. Plain values, so a caller can change one and run the scenario again. |
| [FoodSimulationValuesReader](../../AscendantEmpire.Application/Features/FoodSimulator/Services/FoodSimulationValuesReader.cs) | Loads those figures from the live catalogue rather than the seed classes, so edits made in the Entity Setup Tool count. If the catalogue is incomplete it names everything missing. |
| [FoodSimulation](../../AscendantEmpire.Application/Features/FoodSimulator/Services/FoodSimulation.cs) | Plays the scenario. Pure: it never touches the database, and the same inputs always give the same result. |
| [FoodSimulationResult](../../AscendantEmpire.Application/Features/FoodSimulator/Classes/FoodSimulationResult.cs) | How the run ended, the Round the village finished, and a row for each Round. |

## What it models

A scenario always begins with a Settler, never with a finished village. The Settler either waits on its founding tile or moves to a fresh tile every Turn, then founds on the Turn the scenario names. The tiles it crosses on the way have the founding tile's Biome, with no rivers or MapResource patches. The scenario also says how much of its movement the Settler has left on the founding Turn, because that decides how much work it does.

One Player takes one Turn a Round, and the steps run in the turn pipeline's order:

1. `HarvestSettlementTerritory`: the village's workers take their places and bank what they bring in.
2. The Settler moves, if it is travelling.
3. `Gathering`: the Settler eats off its tile, then from what it carries, and starves for whatever is still missing.
4. `BuildingStructure`: a Turn's work on the village.
5. `HealTroops`: a Settler that did not go short heals.
6. `RegenerateTileSustenance`: the tile the Settler fed on regrows.
7. `RegenerateMapResources`: the patches regrow.
8. `FeedSettlements`: the village's meal, then starvation if it fell short, or else growth, healing and newcomers.

The village has no meal on the Round it finishes, as in the game.

The village counts as the Player's first, so it has a golden age. A scenario can turn that off to compare the two.

### How a run ends

| Outcome | Meaning |
| --- | --- |
| `VillageFinished` | The village finished and the run went the full number of Rounds. |
| `VillageNotFinished` | The Rounds ran out first. |
| `TooFewToFound` | The Settler was below the village's minimum troops, injured included, on its founding Turn. The minimum applies only to starting a village: one already under way can be finished by fewer. |
| `ConstructionAbandoned` | The Settler became too weak to finish within the game's limit, so it gave up. |
| `Starved` | Nobody was left. |

## What it leaves out

- **Anything rolled for.** Starvation kills the average share of its casualties, where the game rolls a share each time. Patches never spread or reseed, so an exhausted patch stays empty.
- **Technology.** Yields, labour and extraction rates are those of a Player with no research. MapResource yields that need research are not harvested.
- **Discovery.** Every patch in the scenario counts as already discovered.
- **Everything else that moves food or people:** combat, trade, camps, further Settlements, and buildings beyond the storage a new village has.

## Keeping it in step with the game

The simulator calls the same calculators as the game and holds no formulas of its own. What it does hold is its own copy of the order they run in, because the real steps read and write the database. If someone adds a pipeline step that affects food or people, or reorders the existing ones, the simulator needs the same change.

[FoodSimulationParityTests](../../AscendantEmpire.Tests/Features/FoodSimulator/FoodSimulationParityTests.cs) checks the two against each other. It builds the real pipeline steps from the application's own registrations, runs them on SQL Server, and compares each Round with the simulator's. The steps it runs are listed in the fixture, so a new step has to be added there too.

| Scenario | What has to match |
| --- | --- |
| A village that is always fed, with a river, patches and a full storehouse | Everything, every Round, including the finishing Round with no meal, the first and last golden age Rounds and the Rounds after. |
| A Settler that goes a little hungry, then founds | Everything, every Round, including the Settler healing and then the village. It never takes more than three casualties in a Round, because at that number nobody dies whatever the game rolls. |
| A Settler with almost nothing to eat | Food eaten and total casualties only, because the game rolls how many of them die. |

Surplus and spare workers are not compared, because the game does not store them. A village going hungry is not compared either.

The parity tests use a small catalogue of their own, so rebalancing the game does not break them.
