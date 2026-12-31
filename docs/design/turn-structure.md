# Turn Structure — Parallel "Turn-Based"

Ascendant Empire is a turn-based game, but battles run on their own rosters in parallel with the
campaign turn order, so it behaves like a *parallel* turn-based game.

## Rosters

A **roster** determines the order in which players take their turns. There is:

- one roster for the **Campaign Map**, and
- a separate roster for **each Battlefield Map**.

The campaign roster (the sequence in which players take their campaign turn) is determined at the
start of the game. With technology and great expense, a player can move their position in the
queue.

## Campaign turns

On the campaign map each player takes their turn in sequence. When every player has had their turn,
a **round** has occurred.

- A campaign turn **begins** at the end of the previous player's turn.
- It **ends** when either the player signifies they have finished, or the campaign turn timer
  expires — whichever comes first.
- Players may **plan moves in advance** (while it is not their turn). When their turn starts, if no
  adverse changes are detected, the pre-programmed moves are actioned automatically, speeding up the
  turn.

### The turn as a record

Each campaign turn is a row in `turns.PlayerTurn`: the queue it belongs to, the round, the player, when
it opened and when it closed. The row is opened **before** the start-of-turn pipeline runs and closed
**after** the end-of-turn pipeline finishes, so everything that happens during a turn happens inside it.

It carries a monotonic counter. Every raw activity record written during the turn — movement, structure
lifecycle, combat — draws a `TurnSequence` from that counter, which is what lets three separate feeds
interleave into a single order across the turn: "rode past the village, then razed it" and "razed the
village, then rode past" are different intelligence, and only a shared counter can tell them apart. See
[intelligence-and-sightings.md](intelligence-and-sightings.md).

The row hangs off the turn queue rather than off the game, so battle lanes get turn records on the same terms. Campaign and battle lanes share one implementation of opening a round, starting a turn, ending it and rolling into the next round: `TurnRoundService`. `CampaignRoundService` and `BattleRoundService` supply only what differs, which is the lane, the pipelines and the turn timer (24 hours on the campaign, none in battle). Commencing a Battle opens battle Round 1 with the attacker's turn.

A lane may have **at most one open turn**, enforced by a filtered unique index. Opening a turn is
idempotent and will close a stale open turn rather than refuse: a lane that could not hand the turn on
would be a game nobody could finish.

Every pipeline step reads and writes through the database context of whoever runs the pipeline, so its work joins that caller's transaction. The whole hand-over is one transaction: ending the turn, rolling the round over and starting the next player's turn all land, or none do. If any step fails, nothing is kept and the turn is still open, so the Player can end it again.

Ending a turn claims it first: the participant is marked as finished before any step runs, on condition that they are still taking that turn. If two requests to end the same turn arrive together, one waits for the other and is then refused, so the steps run once.

A campaign turn and a battle turn can end at the same moment, because they are on different lanes. If both write to the same rows and SQL Server cancels one of them as a deadlock victim, that hand-over is run again from the start, up to three attempts in all. Nothing from a cancelled attempt is kept, so no step's work is done twice. If the last attempt is cancelled too, it fails like any other: its turn stays open and can be ended again. Commencing a Battle and starting a game run inside a larger transaction, so they are not retried.

### What happens when a campaign turn opens

The start-of-turn pipeline runs, in this order:

1. **Alert Sentries** — sentries report what they can see as the turn opens.
2. **Check Unit Supply** — supply is reckoned against the forces in the field. *(Still a stub.)*
3. **Replenish Movement Points** — every one of that player's forces is given its movement allowance.

For why replenishment is per player and runs after supply, see
[unit-movement.md](units/unit-movement.md#replenishment--built).

## Battle turns

While engaged in combat on a battlefield, any engaged empires may have successive combat rounds
that occur **outside** the normal play roster.

- Each battlefield runs on its own roster. The **attacking empire normally gets the first turn.**
- A battle turn begins when the previous player on the battle roster completes their turn, or when
  the player's campaign turn begins — whichever comes first.
- Optionally, there may also be a **battle turn timer**.
- A battlefield may run **more than one round** outside of the players' campaign-map turns. But
  every time it becomes a player's turn on the campaign map, they automatically get a turn on each
  battlefield they are engaged in.
- **Reinforcements cannot enter a battlefield map** until it is the player's turn on the campaign
  map.
- A player's campaign turn and battle turn can be **open at the same time**, and each is ended from its own map. The campaign's **End Turn** is disabled while a battle map is open, so that nobody ends their campaign turn thinking it was the battle's. A battle turn is ended with `POST /turn/battles/{battleId}/end-turn`, which first reports any of the player's forces that can still move on that battlefield. The **End Battle Turn** button is in the battle map's header, beside whose battle turn it is and the battle round. It can only be pressed during the player's own battle turn. If any of their forces can still move or are waiting to be deployed, the first press only warns them, and a second press ends the turn.
- The **side panel** at the right of the campaign map and of a battle map holds one or more tabs, listed down its left edge. The campaign map's has **Notifications**; a battle map's has **Notifications**, **Deployment**, **Forces**, which has a card for each of the player's deployed units, with the selected Force apart from the others and each Command's group bordered, and **Legend**, which names each biome on the explored tiles beside its colour and texture, with a **Show heights** switch below for the height numbers on the map. A tab with nothing to show is left out, and the whole panel goes when no tab has anything. The **Forces** and **Legend** tabs are always there, so a battle map always has a side panel. While the panel is closed, a button opens it at the first tab. Pinning applies to the panel on both maps: a pinned panel starts open, and one the player has closed opens again when a tab that had nothing to show gains something. The **Deployment** tab opens the panel whenever it gains something, pinned or not.
- The **Notifications** tab belongs to the map on screen. On a battle map it lists that battle's forces to deploy and forces that still have a step they can take, and only during the player's own battle turn. On the campaign map it lists everything else, with one line for each battle whose units can still move, which opens that battle map. The campaign's **End Turn** counts each of those battles as one outstanding item. Its **Forces have orders** group lists each force that is building a settlement, or that opened the turn with no movement points and still has none, with the reason beneath its name. A force that spent its movement this turn is not listed. Forces in this group never hold up **End Turn**.
- The battle map **does not poll**. Whose battle turn it is gets read when the map opens, when the window regains focus and after the player ends their own turn, and the map is read again if the turn has changed. A player who keeps the map open and focused doesn't see the turn pass to them until then.

## Worked example

The table below shows how battlefield rounds (right) interleave with campaign-map turns (left). Here
Player 3 attacks Player 1; the battle resolves over three battlefield rounds spread across two
campaign rounds, ending with Player 3 winning.

| Campaign round | Campaign-map turn | Battlefield turn | Battlefield round | Note |
| --- | --- | --- | --- | --- |
| Round 1 | Player 1 turn | | | |
| | Player 2 turn | | | |
| | Player 3 turn | Player 3 turn | Round 1 | Player 3 attacks Player 1 |
| | Player 4 turn | Player 1 turn | | |
| | Player 5 turn | Player 3 turn | Round 2 | |
| Round 2 | Player 1 turn | Player 1 turn | | |
| | Player 2 turn | Player 3 turn | Round 3 | Player 3 wins |
| | Player 3 turn | | | |
| | Player 4 turn | | | |
| | Player 5 turn | | | |
