// API service behind the Manage Cargo toolbar action: moving assets between a tile's map resources and the holds of the
// forces standing on it.
//
// Two calls. The options call says what is lying on the tile and what each selected force is carrying, which is everything the
// dialog needs to offer the player a choice. The take call performs the plan they built, immediately, at the cost of a whole
// turn for each force that ends up carrying more than it started with.
//
// The game and player come from the game token, so nothing player-scoped is sent — and neither is the tile, because the
// resources are taken where the forces already stand. No map resource is named either: the plan is written in assets, and
// which patch each unit is charged against is the server's to decide.

import { http } from "@/api/http";

/** A quantity of one asset the dialog can move, whether it is lying on the tile or already in a hold. */
export interface TakeResourcesAssetStack {
  assetId: number;
  assetDisplayName: string;
  iconPath: string;
  /** Whole units, rounded down, the way the asset ticker reports an amount. */
  quantity: number;
  /** What one unit costs a force's carrying capacity. Zero is weightless, never uncarriable. */
  carryingWeight: number;
}

/** One asset lying on the tile, pooled across every map resource there that yields it. */
export interface TakeResourcesTileAsset extends TakeResourcesAssetStack {
  /**
   * Whether the quantity is this player's own fuzzed figure rather than what is really there.
   *
   * The true quantity never leaves the server, so a plan built on an estimate can ask for more than the patch holds. The order
   * then takes what is actually there and reports the shortfall per force.
   */
  isEstimate: boolean;
}

/** One selected force as the dialog opens on it. */
export interface TakeResourcesForceState {
  unitInstanceId: number;
  displayName: string;
  /** Which template it was built from, for the artwork the client already holds per template. */
  unitTemplateId: number;
  healthyCount: number;
  injuredCount: number;
  initialStrength: number;
  campaignMovementRemaining: number;
  campaignMovementPoints: number;
  /** The share of this round's campaign turn still unspent: 1 is a whole turn, 0 is none. Picking up needs the whole of it. */
  turnRemaining: number;
  /** The weight it can carry in all, its healthy individuals and its player's technologies already counted. */
  carryingCapacity: number;
  /** The weight one individual carries, which is what each wounded individual costs the figure above. */
  carryingCapacityPerIndividual: number;
  carrying: TakeResourcesAssetStack[];
}

/** What the dialog opens with. */
export interface TakeResourcesOptions {
  /** In ascending asset id. Empty where nothing is takeable, which means the tile changed since the toolbar judged it. */
  tileAssets: TakeResourcesTileAsset[];
  /** In ascending force id — which is also the order a short patch is divided in. */
  forces: TakeResourcesForceState[];
  /** Whether what the selection drops here goes into the player's own settlement's store before the ground. */
  dropsIntoSettlement: boolean;
}

/** One asset in a force's plan, and how much of it the force should finish holding. */
export interface TakeResourcesPlannedAsset {
  assetId: number;
  quantity: number;
}

/** What one force should be carrying once the order is done. The whole hold, not the change to it. */
export interface TakeResourcesForcePlan {
  unitInstanceId: number;
  carrying: TakeResourcesPlannedAsset[];
}

export interface TakeResourcesRequest {
  /**
   * A plan per force — a destination, not a list of movements.
   *
   * The server works out the rest: a force holding less than it did funds the forces holding more, whatever is still wanted
   * comes off the tile, and whatever is left over is dropped there. A selected force the plan leaves out is not in the order.
   */
  forces: TakeResourcesForcePlan[];
}

/** One asset the order moved. */
export interface TakeResourcesAssetLine {
  assetId: number;
  assetDisplayName: string;
  /** Whole units, rounded down. */
  amount: number;
}

/** What one force actually came away with, which is not always what the plan asked for. */
export interface TakeResourcesForceOutcome {
  unitInstanceId: number;
  displayName: string;
  /** True for a force that ended up with more of something, whether off the tile or out of another force's hold. */
  spentTurn: boolean;
  /** What arrived, the tile and the other forces counted together. */
  gained: TakeResourcesAssetLine[];
  /** What left, whether it went to another force or was dropped. */
  gaveAway: TakeResourcesAssetLine[];
  /** What the force was promised and did not get, because the patch held less than the estimate suggested. */
  shortfall: TakeResourcesAssetLine[];
}

/** One map resource the order charged. */
export interface TakeResourcesResourceOutcome {
  mapResourceInstanceId: number;
  displayName: string;
  /** Units of the map resource, not of any asset. */
  unitsTaken: number;
  /** A renewable resource is not gone when it empties — it goes dormant and may come back at the end of a round. */
  isExhausted: boolean;
}

/** What the order produced. */
export interface TakeResourcesResult {
  xCoord: number;
  yCoord: number;
  /** In ascending force id. */
  forces: TakeResourcesForceOutcome[];
  /** Every map resource charged. Empty where the plan only moved goods between forces. */
  resources: TakeResourcesResourceOutcome[];
  /**
   * What left the selection's holds, went to no other force, and now lies on the tile for anyone to pick up.
   *
   * Whole units: the fraction of a unit a pile cannot hold is lost.
   */
  dropped: TakeResourcesAssetLine[];
  /** What was dropped in the player's own settlement's territory and went into its stores instead. */
  banked: TakeResourcesAssetLine[];
  /** What was dropped beside a map resource yielding only that asset, and went back into it. */
  returned: TakeResourcesAssetLine[];
}

/**
 * Get what the selection could pick up where it stands, and what each force can do with it.
 *
 * A separate call rather than a payload on the context-actions list, for the same reason the split options are: that list says
 * only whether an action is available, and hanging a per-action payload off it would make every action's contract the union of
 * every action's needs.
 */
export async function getTakeResourcesOptions(forceIds: readonly number[]): Promise<TakeResourcesOptions> {
  // Built by hand rather than through axios's `params` option, which serialises an array as `id[]=1&id[]=2`; the endpoint's
  // [FromQuery(Name = "id")] binds only the repeated `id=1&id=2` form.
  const query = new URLSearchParams(forceIds.map((forceId) => ["id", String(forceId)])).toString();

  const { data } = await http.get<TakeResourcesOptions>(`/force-orders/actions/take-resources/options?${query}`);

  return data;
}

/**
 * Carry out a plan: pick up off the tile, hand goods between forces, and drop what nobody wanted.
 *
 * A refusal is a 400 whose message is written to be shown to the player as it stands — a hold is overloaded, the forces have
 * already moved. The caller shows it rather than rewording it.
 */
export async function takeResources(request: TakeResourcesRequest): Promise<TakeResourcesResult> {
  const { data } = await http.post<TakeResourcesResult>("/force-orders/take-resources", request);

  return data;
}
