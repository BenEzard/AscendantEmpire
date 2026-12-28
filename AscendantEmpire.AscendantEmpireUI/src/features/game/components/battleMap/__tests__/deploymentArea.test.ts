import { deploymentAreaTiles } from "../deploymentArea";

describe("deploymentAreaTiles", () => {
  // The same areas as BattleDeploymentAreaRulesTests on the server, which has to agree.
  it.each([
    ["North", 2, 2, 17, 2],
    ["East", 17, 2, 17, 17],
    ["South", 2, 17, 17, 17],
    ["West", 2, 2, 2, 17],
    ["Centre", 6, 6, 13, 13],
  ] as const)("matches the server's %s area", (area, left, top, right, bottom) => {
    expect(deploymentAreaTiles(area, 20)).toEqual({ left, top, right, bottom });
  });
});
