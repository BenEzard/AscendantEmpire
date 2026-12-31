# Food simulator

The food simulator plays out one Settler and the village it founds, Round by Round, without playing the game. It answers balancing questions such as "how much Forage must a Settler start with to survive founding on a desert?" by running the game's own calculators over a scenario. It is used from the Food Resource Simulator page in the Entity Setup Tool. In code, `FoodSimulation.Run(scenario, values)` plays one run and `FoodSimulation.Compare(scenario, values, trial)` tries a change against the game as it stands.

## Using the page

Open the Entity Setup Tool and press Food Resource Simulator in the toolbar's Testing group. The page needs the `EntitySetupTool` permission, and the button appears only for an account that also holds `FoodSimulator`. The toolbar stays in reach, so a Biome can be edited or the database seeded with the simulator open, and it picks up the new figures. Set the scenario up on the left, press Run, and the current and trial results appear side by side on the right. Changing anything afterwards marks the results as out of date until Run is pressed again.

| Tab | What it holds |
| --- | --- |
| Scenario | The Settler, when it founds, both rations, the golden age, the Rounds to play, and the nine tiles of land with the village in the middle. Select a tile to change its Biome, Geography, rivers and patches. A river belongs to an edge, so it is set on both tiles that share it. |
| Trial values | Every value a trial can change, starting at the game's own. A changed one is highlighted and can be reset, alone, by section or all at once. Only the Biomes and MapResources in the scenario are listed, along with any already changed. |
| Technology | The technologies that arrive, which count in both runs, and the modifiers entered by hand, which count only in the trial's. |

The Settler starts at the size the catalogue gives it, carrying three times that in Forage, as in a Game at High, the Starting Resources level the New Game dialog opens on.

The results give a headline for each run, charts of population and food held, and a table of every figure for every Round, with the trial's highlighted where they differ.

Trial values are never saved. The page names where a lasting change to each one is made: the Biome Manager, the MapResource Type Manager in the Map Editor, the seed or the code. A change made in either manager has to be copied to the seed too, or the next Database > Seed overwrites it.

### The API

Both endpoints need the `FoodSimulator` permission, and both only read. An account holding that permission alone can run simulations through the API without being able to edit a catalogue or seed the database.

| Endpoint | What it does |
| --- | --- |
| `GET /food-simulator/values` | The figures the game plays with now, the technologies a scenario can schedule, the Settler's spawn size and the most Rounds a scenario can run for. |
| `POST /food-simulator/comparison` | Plays a scenario on the current values and on a trial's, and returns both results. |

They exchange plain amounts and percentages (25 is 25%), which [FoodSimulatorMapper](../../AscendantEmpire.Application/Features/FoodSimulator/Services/FoodSimulatorMapper.cs) converts to and from the game's scaled figures. Neither the API nor the page holds a food formula or a rule about what can be played: the simulation refuses what it cannot play, and its message comes back as a 400 for the page to show.

## Instructions for Claude

Use the API to answer a balancing question with figures from the live catalogue. Run it rather than working the answer out from the code.

### Before running

1. The API has to be running at `https://localhost:7242`. If it is not, ask Ben to start it.
2. Sign in as `api-access`, an account that holds only `FoodSimulator`. Its password is not in this repository: read it from the `ASCENDANT_API_PASSWORD` environment variable, and ask Ben if that is not set. Never write the password or a token into a file in the repository.
3. Agree what counts as a good result if the question leaves it open, such as "survives 30 Rounds with nobody lost".

### Running a comparison

Run these in Git Bash from the scratchpad directory, with the scenario in `request.json`. An access token lasts two hours, so one sign-in covers many runs. Sign out when finished.

```bash
API=https://localhost:7242
TOKEN=$(curl -sk -X POST $API/auth/login -H "Content-Type: application/json" -d "{\"username\":\"api-access\",\"password\":\"$ASCENDANT_API_PASSWORD\"}" | node -pe 'JSON.parse(require("fs").readFileSync(0)).token')

curl -sk $API/food-simulator/values -H "Authorization: Bearer $TOKEN" -o values.json
curl -sk -X POST $API/food-simulator/comparison -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" --data-binary @request.json -o result.json

curl -sk -X POST $API/auth/logout -H "Authorization: Bearer $TOKEN"
```

This `request.json` asks whether faster regrowth on Grassland saves a Settler that starts with no Forage:

```json
{
  "scenario": {
    "startingTroops": 100,
    "startingForage": 0,
    "foundingTile": { "biome": "Grassland" },
    "surroundingTiles": [
      { "biome": "Grassland" }, { "biome": "Grassland" }, { "biome": "Grassland" }, { "biome": "Grassland" },
      { "biome": "Grassland" }, { "biome": "Grassland" }, { "biome": "Grassland" }, { "biome": "Grassland" }
    ],
    "rounds": 30
  },
  "trial": {
    "biomes": [{ "biomeType": "Grassland", "regenerationPercent": 85 }]
  }
}
```

[CompareFoodSimulationDto](../../AscendantEmpire.BackendContracts/FoodSimulator/CompareFoodSimulation/CompareFoodSimulationDto.cs) and [FoodSimulationTrialDto](../../AscendantEmpire.BackendContracts/FoodSimulator/CompareFoodSimulation/FoodSimulationTrialDto.cs) list every field and its default. Leave `trial` out to play the current values alone: both results come back the same.

### Getting it right

- **Start from `values.json`.** It has the current figures, the Settler's size (`settlerSpawnSize`), the Round cap, and the Ids that MapResource types, Assets and technologies are named by. Ids differ between databases, so never reuse one from an earlier session.
- **Send all eight surrounding tiles,** row by row from the north-west and leaving out the founding tile. Fewer are accepted, but the village then has less land than it would in the game.
- **Set a river on both tiles that share its edge.** The page does this for you, but the API does not check it.
- **Change one thing at a time** when looking for a cause. A trial can change several, but the result will not say which one mattered.
- **Use a trial for a change to the game and the scenario for a change of circumstances.** Starting Forage, land and technologies belong to the scenario, so comparing two of them takes two requests.
- **A 400 explains itself.** Its `errors` say what the simulation refused.

### Reporting the result

- Give the outcome, the Round the village finished, the lowest population and the population at the end, for the current values and the trial's.
- Say which scenario was played, and repeat anything from "What it leaves out" that could change the answer. Starvation uses average casualties, so a real game can go better or worse.
- Name where a lasting change would be made, and do not make it unless asked. The database can differ from the seed, so say so if a figure in `values.json` does not match it.

## The parts

| Part | What it does |
| --- | --- |
| [FoodSimulationScenario](../../AscendantEmpire.Application/Features/FoodSimulator/Classes/FoodSimulationScenario.cs) | What to play: the Settler, the land, when it founds, the rations, the technologies that arrive and how many Rounds. |
| [FoodSimulationValues](../../AscendantEmpire.Application/Features/FoodSimulator/Classes/FoodSimulationValues.cs) | The figures to play it with. From the catalogue: Biomes, MapResource types, diets, the Settler design, the village's build points, and the yield bonuses and MapResource types each technology grants. From code: [FoodSimulationRules](../../AscendantEmpire.Application/Features/FoodSimulator/Classes/FoodSimulationRules.cs), which start at the calculators' own constants. |
| [FoodSimulationTrial](../../AscendantEmpire.Application/Features/FoodSimulator/Classes/FoodSimulationTrial.cs) | The changes to try out. Anything left unset keeps the game's current value. |
| [FoodSimulationValuesReader](../../AscendantEmpire.Application/Features/FoodSimulator/Services/FoodSimulationValuesReader.cs) | Loads those figures from the live catalogue rather than the seed classes, so edits made in the Entity Setup Tool count. If the catalogue is incomplete it names everything missing. |
| [FoodSimulation](../../AscendantEmpire.Application/Features/FoodSimulator/Services/FoodSimulation.cs) | Plays the scenario. Pure: it never touches the database, and the same inputs always give the same result. |
| [FoodSimulationResult](../../AscendantEmpire.Application/Features/FoodSimulator/Classes/FoodSimulationResult.cs) | How the run ended, the Round the village finished, and a row for each Round. |

## What it models

A scenario always begins with a Settler, never with a finished village. The Settler either waits on its founding tile or moves to a fresh tile every Turn, then founds on the Turn the scenario names. The tiles it crosses on the way have the founding tile's Biome, with no rivers or MapResource patches. The scenario also says how much of its movement the Settler has left on the founding Turn, because that decides how much work it does.

One Player takes one Turn a Round, and the steps run in the turn pipeline's order:

1. `HarvestSettlementTerritory`: the village's workers take their places and bank what they bring in. Beyond the village's own tile, the game picks every tile, afresh each Round.
2. The Settler moves, if it is travelling.
3. `Gathering`: the Settler eats off its tile, then from what it carries, and starves for whatever is still missing.
4. `BuildingStructure`: a Turn's work on the village.
5. `HealTroops`: a Settler that did not go short heals.
6. `RegenerateTileSustenance`: the tile the Settler fed on regrows.
7. `RegenerateMapResources`: the patches regrow.
8. `FeedSettlements`: the village's meal, then starvation if it fell short, or else growth, healing and newcomers.

The village has no meal on the Round it finishes, as in the game.

The village counts as the Player's first, so it has a golden age. A scenario can turn that off to compare the two.

A scenario the game could not play is refused, such as a village founded on water or a patch on terrain its MapResource type has no habitat for. So is one longer than `FoodSimulation.MAX_ROUNDS`, which is 50.

### How a run ends

| Outcome | Meaning |
| --- | --- |
| `VillageFinished` | The village finished and the run went the full number of Rounds. |
| `VillageNotFinished` | The Rounds ran out first. |
| `TooFewToFound` | The Settler was below the village's minimum troops, injured included, on its founding Turn. The minimum applies only to starting a village: one already under way can be finished by fewer. |
| `ConstructionAbandoned` | The Settler became too weak to finish within the game's limit, so it gave up. |
| `Starved` | Nobody was left. |

## Trying out a change

`Compare` plays the same scenario twice, on the values it is given and on a copy with the trial's changes made, and returns both results. The values it is given are not altered, and nothing is saved to the catalogue.

A trial can change:

| Value | Set for |
| --- | --- |
| Base yields, including the River Fish of a Medium edge, Regeneration Percent and labour requirement | Each Biome |
| Amount per unit | Each Asset a MapResource type yields |
| Maximum quantity and growth | Each habitat of a MapResource type, named by the Biome and Geography the catalogue gives it. What a patch starts with is part of the scenario instead. |
| Village build points | The village |
| Food per new person and the growth cap | Every village |
| Starvation severity | The Settler and the village alike |
| Productivity and fertility | Each ration |
| The percentage per river edge | Every river |
| Take rate, a share of what a patch held when the village first worked it | Each extraction method a village works patches by |
| Healing rate | The village, and separately the Settler on unowned land |
| Golden age length, growth cap and newcomers | The village's golden age |

A figure the game could not play with is refused, such as no food per new person or a Biome the values do not hold.

### Technology and modifiers

A scenario names the technologies that arrive and the Round each one counts from. What they bring is the technology's real grants. They count in both runs of a comparison, because a real technology is part of the game as it stands. Bonuses to a tile's yield and to a MapResource's harvest both count, and so does opening a MapResource type that requires research: until then its patches feed nobody and are not harvested, though they still regrow. A technology that grants none of these is refused, because it would change nothing here.

A trial can also carry modifiers entered by hand, for bonuses no technology grants yet: yield by resource and Biome, labour requirement by Biome, take rate by extraction method, and the maximum yield bonus of a MapResource by Biome and Geography (`patchYieldModifiers` in the API; the page sets no Geography). Leaving out the Biome, Geography or method applies one to all of them. They count only in the trial's run.

A bonus that arrives in a Round counts from that Round's harvest. The game discovers a technology at the end of a Turn, after `Gathering`, so this is the Round after its discovery. Round 1 means the Player starts with it. Bonuses combine as the game combines them, through the same code its readers use: percentages are summed and applied to the base, then flat amounts are added.

Research itself is not simulated, and a technology's prerequisites are not checked.

## What it leaves out

- **Anything rolled for.** Starvation kills the average share of its casualties, where the game rolls a share each time. A MapResource's yield bonus counts at half its maximum every Round, which is what the game's roll averages. Patches never spread or reseed, so an exhausted patch stays empty.
- **What technology does beyond food.** Only yield bonuses and the MapResource types it opens are read from a technology.
- **Discovery.** Every patch in the scenario counts as already discovered.
- **Everything else that moves food or people:** combat, trade, camps, further Settlements, and buildings beyond the storage a new village has.

## Keeping it in step with the game

The simulator calls the same calculators as the game and holds no formulas of its own. What it does hold is its own copy of the order they run in, because the real steps read and write the database. If someone adds a pipeline step that affects food or people, or reorders the existing ones, the simulator needs the same change.

[FoodSimulationParityTests](../../AscendantEmpire.Tests/Features/FoodSimulator/FoodSimulationParityTests.cs) checks the two against each other. It builds the real pipeline steps from the application's own registrations, runs them on SQL Server, and compares each Round with the simulator's. The steps it runs are listed in the fixture, so a new step has to be added there too.

| Scenario | What has to match |
| --- | --- |
| A village that is always fed, with a river, patches, a full storehouse and spare workers | Everything, every Round, including the finishing Round with no meal, the first and last golden age Rounds and the Rounds after. |
| A Settler that goes a little hungry, then founds | Everything, every Round, including the Settler healing and then the village. It never takes more than three casualties in a Round, because at that number nobody dies whatever the game rolls. |
| A Settler with almost nothing to eat | Food eaten and total casualties only, because the game rolls how many of them die. |
| A village that gains a technology, then labour and take-rate modifiers, part-way through | Everything, every Round, including the first harvest each bonus counts in. The bonuses make the village drop one of its Auto tiles and reorder others. |

Surplus is not compared, because the game does not store it. A village going hungry is not compared either.

The parity tests use a small catalogue of their own, so rebalancing the game does not break them.
